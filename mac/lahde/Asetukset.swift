import Foundation
import Combine

/// Polut: kaikki sovelluksen tiedot ovat käyttäjän omassa Application Support -kansiossa.
enum Polut {
    static var juuri: URL = {
        let ymp = ProcessInfo.processInfo.environment["KUISKAIN_KANSIO"]
        let u = ymp.map { URL(fileURLWithPath: $0) } ?? FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent("Kuiskain")
        try? FileManager.default.createDirectory(at: u, withIntermediateDirectories: true)
        return u
    }()
    static var asetukset: URL { juuri.appendingPathComponent("asetukset.json") }
    static var sanasto: URL { juuri.appendingPathComponent("sanasto.json") }
    static var historia: URL { juuri.appendingPathComponent("historia.jsonl") }
    static var avain: URL { juuri.appendingPathComponent("elevenlabs.key") }
    static var malli: URL { juuri.appendingPathComponent("varamalli.bin") }
    static var aanet: URL {
        let u = juuri.appendingPathComponent("aanet")
        try? FileManager.default.createDirectory(at: u, withIntermediateDirectories: true)
        return u
    }
}

func loki(_ s: String) {
    let rivi = "\(ISO8601DateFormatter().string(from: Date())) \(s)\n"
    let u = Polut.juuri.appendingPathComponent("loki.txt")
    if let k = (try? FileManager.default.attributesOfItem(atPath: u.path)[.size]) as? Int, k > 1_000_000 { try? FileManager.default.removeItem(at: u) }
    if let h = try? FileHandle(forWritingTo: u) { _ = try? h.seekToEnd(); try? h.write(contentsOf: rivi.data(using: .utf8)!); try? h.close() }
    else { try? rivi.data(using: .utf8)!.write(to: u) }
}

struct AsetusTiedot: Codable, Equatable {
    var kayttoliittyma = "auto"           // auto | fi | en
    var kieli = Puhekieli.oletus
    var tapa = "pilvi"                    // pilvi | paikallinen
    var pitonappain = Pitonappain.oikeaCmd
    var nopeaPainallus = true
    var pikanappain: Pikanappain? = .oletus
    var lahetaEnterilla = false
    var valilyontiPeraan = true
    var mikrofoni: String? = nil          // nil = Macin oletusmikrofoni
    var aanimerkit = true
    var siistiTaytesanat = true
    var numerotNumeroina = true
    var pikkuikkunaAina = true
    var aanetPaivia = 30
    var paivitykset = true
    var ikkunaX: Double? = nil
    var ikkunaY: Double? = nil
    var kayttoonotettu = false
    var vainPaikallinen: Bool { tapa == "paikallinen" }

    init() {}
    init(from d: Decoder) throws {        // puuttuva tai vieras kenttä saa oletuksen, joten uusi versio ei hukkaa vanhoja asetuksia
        let c = try d.container(keyedBy: CodingKeys.self), o = AsetusTiedot()
        func lue<A: Decodable>(_ k: CodingKeys, _ oletus: A) -> A { ((try? c.decodeIfPresent(A.self, forKey: k)) ?? nil) ?? oletus }
        kayttoliittyma = lue(.kayttoliittyma, o.kayttoliittyma); kieli = lue(.kieli, o.kieli); tapa = lue(.tapa, o.tapa)
        pitonappain = lue(.pitonappain, o.pitonappain); nopeaPainallus = lue(.nopeaPainallus, o.nopeaPainallus)
        if c.contains(.pikanappain) { pikanappain = (try? c.decodeIfPresent(Pikanappain.self, forKey: .pikanappain)) ?? nil }
        lahetaEnterilla = lue(.lahetaEnterilla, o.lahetaEnterilla); valilyontiPeraan = lue(.valilyontiPeraan, o.valilyontiPeraan)
        mikrofoni = (try? c.decodeIfPresent(String.self, forKey: .mikrofoni)) ?? nil
        aanimerkit = lue(.aanimerkit, o.aanimerkit); siistiTaytesanat = lue(.siistiTaytesanat, o.siistiTaytesanat); numerotNumeroina = lue(.numerotNumeroina, o.numerotNumeroina)
        pikkuikkunaAina = lue(.pikkuikkunaAina, o.pikkuikkunaAina); aanetPaivia = lue(.aanetPaivia, o.aanetPaivia); paivitykset = lue(.paivitykset, o.paivitykset)
        ikkunaX = (try? c.decodeIfPresent(Double.self, forKey: .ikkunaX)) ?? nil; ikkunaY = (try? c.decodeIfPresent(Double.self, forKey: .ikkunaY)) ?? nil
        kayttoonotettu = lue(.kayttoonotettu, false)
    }
    func encode(to e: Encoder) throws {
        var c = e.container(keyedBy: CodingKeys.self)
        try c.encode(kayttoliittyma, forKey: .kayttoliittyma); try c.encode(kieli, forKey: .kieli); try c.encode(tapa, forKey: .tapa)
        try c.encode(pitonappain, forKey: .pitonappain); try c.encode(nopeaPainallus, forKey: .nopeaPainallus)
        try c.encode(pikanappain, forKey: .pikanappain)      // null = käyttäjä poisti pikanäppäimen
        try c.encode(lahetaEnterilla, forKey: .lahetaEnterilla); try c.encode(valilyontiPeraan, forKey: .valilyontiPeraan); try c.encodeIfPresent(mikrofoni, forKey: .mikrofoni)
        try c.encode(aanimerkit, forKey: .aanimerkit); try c.encode(siistiTaytesanat, forKey: .siistiTaytesanat); try c.encode(numerotNumeroina, forKey: .numerotNumeroina)
        try c.encode(pikkuikkunaAina, forKey: .pikkuikkunaAina); try c.encode(aanetPaivia, forKey: .aanetPaivia); try c.encode(paivitykset, forKey: .paivitykset)
        try c.encodeIfPresent(ikkunaX, forKey: .ikkunaX); try c.encodeIfPresent(ikkunaY, forKey: .ikkunaY); try c.encode(kayttoonotettu, forKey: .kayttoonotettu)
    }
    enum CodingKeys: String, CodingKey { case kayttoliittyma, kieli, tapa, pitonappain, nopeaPainallus, pikanappain, lahetaEnterilla, valilyontiPeraan, mikrofoni, aanimerkit, siistiTaytesanat, numerotNumeroina, pikkuikkunaAina, aanetPaivia, paivitykset, ikkunaX, ikkunaY, kayttoonotettu }
}

final class Asetukset: ObservableObject {
    static let yhteinen = Asetukset()
    @Published var t: AsetusTiedot { didSet { tallenna() } }
    private init() {
        t = (try? JSONDecoder().decode(AsetusTiedot.self, from: Data(contentsOf: Polut.asetukset))) ?? AsetusTiedot()
    }
    private func tallenna() {
        let e = JSONEncoder(); e.outputFormatting = [.prettyPrinted, .sortedKeys]
        try? e.encode(t).write(to: Polut.asetukset, options: .atomic)
    }
    /// Tallentaa avaimen niin, että vain käyttäjä voi lukea tiedoston.
    static func tallennaAvain(_ a: String) -> Bool {
        let s = a.trimmingCharacters(in: .whitespacesAndNewlines); guard s.count >= 20, !s.contains(" ") else { return false }
        try? FileManager.default.removeItem(at: Polut.avain)
        return FileManager.default.createFile(atPath: Polut.avain.path, contents: Data(s.utf8), attributes: [.posixPermissions: 0o600])
    }
    static func poistaAvain() { try? FileManager.default.removeItem(at: Polut.avain) }
    /// Avain luetaan tiedostosta, jonka oikeudet ovat vain käyttäjällä.
    static func avain() -> String? {
        guard let s = try? String(contentsOf: Polut.avain, encoding: .utf8).trimmingCharacters(in: .whitespacesAndNewlines), !s.isEmpty else { return nil }
        return s
    }
}

struct Korvaus: Codable, Identifiable, Equatable {
    var id = UUID()
    var vaarin: String
    var oikein: String
}

struct SanastoTiedot: Codable {
    var sanat: [String] = []
    var korvaukset: [Korvaus] = []
}

final class Sanasto: ObservableObject {
    static let yhteinen = Sanasto()
    static let enintaanSanoja = 100, enintaanMerkkeja = 1000   // suoratoistomallin rajat
    @Published var t: SanastoTiedot { didSet { tallenna(); Siistija.nollaa() } }
    private init() {
        if let d = try? Data(contentsOf: Polut.sanasto), let x = try? JSONDecoder().decode(SanastoTiedot.self, from: d) { t = x }
        else { t = SanastoTiedot() }
    }
    private func tallenna() {
        let e = JSONEncoder(); e.outputFormatting = [.prettyPrinted, .sortedKeys]
        try? e.encode(t).write(to: Polut.sanasto, options: .atomic)
    }
    /// Listan alusta niin monta sanaa kuin malli ottaa.
    var mallille: [String] {
        var ulos: [String] = [], n = 0
        for s in t.sanat where ulos.count < Self.enintaanSanoja && n + s.count <= Self.enintaanMerkkeja { ulos.append(s); n += s.count }
        return ulos
    }
    func lisaa(sana: String) {
        let s = sana.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !s.isEmpty, s.count <= 50, s.rangeOfCharacter(from: CharacterSet(charactersIn: "<>{}[]\\")) == nil else { return }
        t.sanat.removeAll { $0.caseInsensitiveCompare(s) == .orderedSame }
        t.sanat.insert(s, at: 0)
    }
    func lisaa(vaarin: String, oikein: String) {
        let v = vaarin.trimmingCharacters(in: .whitespacesAndNewlines), o = oikein.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !v.isEmpty, !o.isEmpty, v != o else { return }
        t.korvaukset.removeAll { $0.vaarin.caseInsensitiveCompare(v) == .orderedSame }
        t.korvaukset.insert(Korvaus(vaarin: v, oikein: o), at: 0)
    }
}
