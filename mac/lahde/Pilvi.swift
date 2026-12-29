import Foundation

enum TunnistusVirhe: Error, LocalizedError {
    case eiYhteytta(String), aikaLoppui, eiAvainta, avainEiKelpaa, tunnitLoppu, eiMallia, eiPuhetta
    var errorDescription: String? {
        switch self {
        case .eiYhteytta(let s): return T("Ei yhteyttä", "No connection") + ": \(s)"
        case .aikaLoppui: return T("Palvelu ei vastannut ajoissa", "The service did not answer in time")
        case .eiAvainta: return T("Avain puuttuu", "API key missing")
        case .avainEiKelpaa: return T("Avain ei kelpaa", "API key not accepted")
        case .tunnitLoppu: return T("ElevenLabsin tunnit loppuivat", "ElevenLabs quota used up")
        case .eiMallia: return T("Puhemalli puuttuu tältä koneelta", "No speech model on this Mac")
        case .eiPuhetta: return T("En kuullut puhetta", "I heard no speech")
        }
    }
}

/// Yksi sanelu = yksi yhteys. Ääni lähetetään jo puheen aikana, joten lopussa odotetaan vain viimeistä palaa.
final class PilviYhteys: NSObject, URLSessionWebSocketDelegate {
    static var osoite = ProcessInfo.processInfo.environment["KUISKAIN_WSS"] ?? "wss://api.elevenlabs.io/v1/speech-to-text/realtime"
    private let jono = DispatchQueue(label: "sanelu.pilvi")
    private var tehtava: URLSessionWebSocketTask?
    private var istunto: URLSession?
    private var valmisVastaanottoon = false, lopetettu = false, loppuLahetetty = false
    private var odottavat: [String] = []
    private var osat: [String] = []
    private var virhe: Error?
    private var jatko: CheckedContinuation<String, Error>?
    private let avattu = Date()
    private var lahetetty = 0, vastaus = 0

    var onkoVirhe: Bool { jono.sync { virhe != nil } }
    /// Yhteys ei ole auennut kohtuuajassa: netti on poikki, vaikka verkko näyttäisi olevan päällä.
    var onkoJumissa: Bool { jono.sync { virhe != nil || (!valmisVastaanottoon && Date().timeIntervalSince(avattu) > 1.5) } }

    init?(sanat: [String]) {
        guard let avain = Asetukset.avain(), var c = URLComponents(string: Self.osoite) else { return nil }
        super.init()
        c.queryItems = [URLQueryItem(name: "model_id", value: "scribe_v3_live"), 
                        URLQueryItem(name: "audio_format", value: "pcm_16000"), URLQueryItem(name: "commit_strategy", value: "manual")] + sanat.map { URLQueryItem(name: "keyterms", value: $0) }
        let kieli = Asetukset.yhteinen.t.kieli
        if kieli != "auto" { c.queryItems?.append(URLQueryItem(name: "language_code", value: kieli)) }
        c.percentEncodedQuery = c.percentEncodedQuery?.replacingOccurrences(of: "+", with: "%2B")
        guard let u = c.url else { return nil }
        var r = URLRequest(url: u); r.setValue(avain, forHTTPHeaderField: "xi-api-key"); r.timeoutInterval = 8
        let k = URLSessionConfiguration.ephemeral; k.waitsForConnectivity = false
        istunto = URLSession(configuration: k, delegate: self, delegateQueue: nil)
        tehtava = istunto!.webSocketTask(with: r); tehtava!.maximumMessageSize = 8 << 20
        tehtava!.resume(); lue()
    }

    private func lue() {
        tehtava?.receive { [weak self] tulos in
            guard let s = self else { return }
            s.jono.async {
                switch tulos {
                case .failure(let e):
                    let koodi = (s.tehtava?.response as? HTTPURLResponse)?.statusCode ?? 0      // väärä avain hylätään jo yhteyttä avattaessa
                    s.epaonnistui(koodi == 401 || koodi == 403 ? TunnistusVirhe.avainEiKelpaa : TunnistusVirhe.eiYhteytta(e.localizedDescription)); return
                case .success(let v): if case .string(let x) = v, let d = x.data(using: .utf8), let m = try? JSONSerialization.jsonObject(with: d) as? [String: Any] { s.viesti(m) }
                }
                if !s.lopetettu { s.lue() }
            }
        }
    }

    private func viesti(_ m: [String: Any]) {
        let tyyppi = m["message_type"] as? String ?? ""
        switch tyyppi {
        case "session_started": valmisVastaanottoon = true; odottavat.forEach(laheta); odottavat = []
        case "partial_transcript": break
        case let x where x.hasPrefix("committed_transcript"):
            if let t = (m["text"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines), !t.isEmpty { osat.append(t) }
            if loppuLahetetty {      // yli 30 s sanelussa palvelu vahvistaa osia itse, joten odotetaan hetki, tuleeko vielä oikea loppu
                vastaus += 1; let n = vastaus
                if lahetetty < 30 * 32000 { onnistui() } else { jono.asyncAfter(deadline: .now() + 0.35) { [weak self] in if let s = self, s.vastaus == n, !s.lopetettu { s.onnistui() } } }
            }
        default:
            let s = (m["error"] as? String) ?? (m["message"] as? String) ?? tyyppi
            let kaikki = (tyyppi + " " + s).lowercased()
            if tyyppi.contains("auth") || kaikki.contains("invalid api key") || kaikki.contains("invalid_api_key") || kaikki.contains("missing_permissions") { epaonnistui(TunnistusVirhe.avainEiKelpaa) }
            else if kaikki.contains("quota") || kaikki.contains("insufficient_funds") { epaonnistui(TunnistusVirhe.tunnitLoppu) }
            else if ["error", "exceeded", "limit", "throttled", "overflow", "exhausted", "unaccepted"].contains(where: tyyppi.contains) { epaonnistui(TunnistusVirhe.eiYhteytta(s)) }
        }
    }

    private func laheta(_ s: String) {
        tehtava?.send(.string(s)) { [weak self] e in if let e { self?.jono.async { self?.epaonnistui(TunnistusVirhe.eiYhteytta(e.localizedDescription)) } } }
    }

    func syota(_ d: Data, loppu: Bool = false) {
        jono.async { [self] in
            guard !lopetettu, virhe == nil else { return }
            let s = "{\"message_type\":\"input_audio_chunk\",\"audio_base_64\":\"\(d.base64EncodedString())\",\"commit\":\(loppu),\"sample_rate\":16000}"
            lahetetty += d.count; if loppu { loppuLahetetty = true }
            if valmisVastaanottoon { laheta(s) } else { odottavat.append(s) }
        }
    }

    func viimeistele(_ jaljella: Data, aika: Double) async throws -> String {
        syota(jaljella, loppu: true)
        return try await withCheckedThrowingContinuation { j in
            jono.async { [self] in
                if let v = virhe { sulje(); j.resume(throwing: v); return }
                jatko = j
                jono.asyncAfter(deadline: .now() + aika) { [weak self] in self?.epaonnistui(TunnistusVirhe.aikaLoppui) }
            }
        }
    }

    func peru() { jono.async { self.sulje() } }

    private func onnistui() { let j = jatko; jatko = nil; let t = osat.joined(separator: " "); sulje(); j?.resume(returning: t) }
    private func epaonnistui(_ e: Error) {
        guard !lopetettu else { return }
        if virhe == nil { virhe = e; loki("pilvi: \(e.localizedDescription)") }
        if let j = jatko { jatko = nil; sulje(); j.resume(throwing: e) }
    }
    private func sulje() { lopetettu = true; tehtava?.cancel(with: .normalClosure, reason: nil); tehtava = nil; istunto?.finishTasksAndInvalidate(); istunto = nil }

    /// Kokeilee avainta avaamalla yhteyden. Ääntä ei lähetetä, joten kokeilu ei kuluta tunteja.
    static func kokeile() async -> TunnistusVirhe? {
        guard let y = PilviYhteys(sanat: []) else { return .eiAvainta }
        defer { y.peru() }
        for _ in 0..<80 {
            let (auki, v): (Bool, Error?) = y.jono.sync { (y.valmisVastaanottoon, y.virhe) }
            if let v { return v as? TunnistusVirhe ?? .eiYhteytta(v.localizedDescription) }
            if auki { return nil }
            try? await Task.sleep(nanoseconds: 100_000_000)
        }
        return .aikaLoppui
    }
}
