import Foundation

struct Merkinta: Codable, Identifiable, Equatable {
    var id: String
    var aika: Date
    var kesto: Double
    var teksti: String
    var raaka: String
    var lahde: String       // pilvi | paikallinen | peruttu | hiljainen | virhe
    var odotus: Double
}

/// Jokainen sanelu tallennetaan rivinä tiedostoon. Sama tunniste uudelleen = uudempi rivi voittaa.
final class Historia: ObservableObject {
    static let yhteinen = Historia()
    @Published private(set) var rivit: [Merkinta] = []
    private let jono = DispatchQueue(label: "sanelu.historia")
    private init() {
        var h: [String: Merkinta] = [:]
        let d = JSONDecoder(); d.dateDecodingStrategy = .iso8601
        for r in ((try? String(contentsOf: Polut.historia, encoding: .utf8)) ?? "").split(separator: "\n") {
            if let m = try? d.decode(Merkinta.self, from: Data(r.utf8)) { h[m.id] = m }
        }
        rivit = h.values.sorted { $0.aika > $1.aika }
    }
    func lisaa(_ m: Merkinta) {
        rivit.removeAll { $0.id == m.id }
        rivit.insert(m, at: rivit.firstIndex { $0.aika <= m.aika } ?? rivit.count)
        jono.async {
            let e = JSONEncoder(); e.dateEncodingStrategy = .iso8601
            guard var x = try? e.encode(m) else { return }; x.append(10)
            if let h = try? FileHandle(forWritingTo: Polut.historia) { _ = try? h.seekToEnd(); try? h.write(contentsOf: x); try? h.close() } else { try? x.write(to: Polut.historia) }
        }
    }
    static func aani(_ id: String) -> URL? {
        for p in ["m4a", "pcm"] { let u = Polut.aanet.appendingPathComponent("\(id).\(p)"); if FileManager.default.fileExists(atPath: u.path) { return u } }
        return nil
    }
    /// Äänet säilyvät asetuksissa valitun ajan (0 = vain epäonnistuneet, kunnes ne tunnistetaan uudelleen), tekstit aina.
    func siivoa() {
        let paivia = Asetukset.yhteinen.t.aanetPaivia
        let epaonnistuneet = Set(rivit.filter { $0.lahde == "virhe" }.map(\.id)), tunnetut = Set(rivit.map(\.id))
        let raja = Date().addingTimeInterval(-Double(paivia) * 86400)
        for u in (try? FileManager.default.contentsOfDirectory(at: Polut.aanet, includingPropertiesForKeys: [.contentModificationDateKey])) ?? [] where ["m4a", "pcm"].contains(u.pathExtension) {
            let id = u.deletingPathExtension().lastPathComponent
            if !tunnetut.contains(id) && u.pathExtension == "pcm" || paivia == 0 && epaonnistuneet.contains(id) { continue }      // kesken jäänyt palautetaan ensin
            if let p = try? u.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate, p < raja { try? FileManager.default.removeItem(at: u) }
        }
    }
    func poista(_ id: String) {
        rivit.removeAll { $0.id == id }; if let u = Self.aani(id) { try? FileManager.default.removeItem(at: u) }
        kirjoitaKaikki()
    }
    func tyhjenna() {
        rivit = []; kirjoitaKaikki()
        for u in (try? FileManager.default.contentsOfDirectory(at: Polut.aanet, includingPropertiesForKeys: [.contentModificationDateKey])) ?? [] {
            // Juuri nyt tallentuva ääni kuuluu käynnissä olevaan saneluun.
            if u.pathExtension == "pcm", let p = try? u.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate, Date().timeIntervalSince(p) < 5 { continue }
            if ["m4a", "pcm"].contains(u.pathExtension) { try? FileManager.default.removeItem(at: u) }
        }
    }
    private func kirjoitaKaikki() {
        let r = Array(rivit.reversed())
        jono.async {
            let e = JSONEncoder(); e.dateEncodingStrategy = .iso8601; var d = Data()
            for m in r { if let x = try? e.encode(m) { d.append(x); d.append(10) } }
            try? d.write(to: Polut.historia, options: .atomic)
        }
    }
    /// Ääni, jolla ei ole riviä: sovellus tai kone sammui kesken sanelun.
    func keskenJaaneet() -> [String] {
        let on = Set(rivit.map(\.id))
        return ((try? FileManager.default.contentsOfDirectory(atPath: Polut.aanet.path)) ?? []).filter { $0.hasSuffix(".pcm") }.map { String($0.dropLast(4)) }.filter { !on.contains($0) }
    }
}
