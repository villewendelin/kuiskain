import Foundation

/// Varamalli (Whisper large-v3) omalla koneella. Ladataan muistiin vain tarvittaessa ja vapautetaan käytön jälkeen.
final class Paikallinen {
    static let yhteinen = Paikallinen()
    private let jono = DispatchQueue(label: "sanelu.paikallinen", qos: .userInitiated)
    private var malli: OpaquePointer?
    private var viimeksi = Date()
    var onko: Bool { FileManager.default.fileExists(atPath: Polut.malli.path) }

    func lataaValmiiksi() { jono.async { _ = self.lataa() } }

    private func lataa() -> Bool {
        viimeksi = Date()
        if malli != nil { return true }
        guard onko else { return false }
        whisper_log_set({ _, _, _ in }, nil)
        var p = whisper_context_default_params(); p.use_gpu = true; p.flash_attn = true
        let t = Date()
        malli = whisper_init_from_file_with_params(Polut.malli.path, p)
        loki(String(format: "varamalli ladattu %.2f s", Date().timeIntervalSince(t)))
        ajastaVapautus()
        return malli != nil
    }

    private func ajastaVapautus() {
        jono.asyncAfter(deadline: .now() + 60) { [self] in
            guard malli != nil else { return }
            if Date().timeIntervalSince(viimeksi) > 240 { whisper_free(malli); malli = nil; loki("varamalli vapautettu muistista") } else { ajastaVapautus() }
        }
    }
    func vapauta() { jono.sync { if malli != nil { whisper_free(malli); malli = nil } } }

    private static func aanikonteksti(_ naytteita: Int) -> Int32 {
        let yksikot: Int = naytteita / 320 + 200
        return Int32((yksikot + 63) / 64 * 64)
    }
    func tunnista(_ pcm: Data, sanat: [String]) async throws -> String {
        try await withCheckedThrowingContinuation { j in
            jono.async { [self] in
                guard lataa(), let m = malli else { j.resume(throwing: TunnistusVirhe.eiMallia); return }
                var f = pcm.withUnsafeBytes { $0.bindMemory(to: Int16.self).map { Float($0) / 32768 } }
                if f.count < 17600 { f += [Float](repeating: 0, count: 17600 - f.count) }     // Whisper vaatii yli sekunnin
                var p = whisper_full_default_params(WHISPER_SAMPLING_GREEDY)
                p.n_threads = 4; p.no_timestamps = false; p.no_context = true; p.print_progress = false; p.print_realtime = false; p.print_timestamps = false; p.suppress_blank = true
                // Whisper käsittelee aina 30 sekuntia, vaikka sanelu kestäisi kolme. Lyhyt sanelu rajataan omaan pituuteensa (50 yksikköä sekunnissa).
                // Neljän sekunnin varaus pitää tarkkuuden ennallaan: pienemmällä virheet lisääntyivät mittauksessa. Pitkässä sanelussa hyöty on pieni, joten sitä ei rajata.
                if f.count <= 10 * 16000 { p.audio_ctx = Self.aanikonteksti(f.count) }
                let kieli = Asetukset.yhteinen.t.kieli
                let vihje = sanat.isEmpty ? "" : (kieli == "fi" ? "Sanelu suomeksi. " : "") + sanat.prefix(45).joined(separator: ", ") + "."
                let r: Int32 = kieli.withCString { k in vihje.withCString { v in
                    p.language = k; p.initial_prompt = v
                    return whisper_full(m, p, f, Int32(f.count))
                } }
                viimeksi = Date()
                guard r == 0 else { j.resume(throwing: TunnistusVirhe.eiYhteytta("whisper \(r)")); return }
                let t = (0..<whisper_full_n_segments(m)).map { String(cString: whisper_full_get_segment_text(m, $0)) }.joined()
                j.resume(returning: t.trimmingCharacters(in: .whitespacesAndNewlines))
            }
        }
    }
}
