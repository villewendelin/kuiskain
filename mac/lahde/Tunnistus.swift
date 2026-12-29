import Foundation
import Network

final class Verkko {
    static let yhteinen = Verkko()
    private let m = NWPathMonitor()
    private(set) var paalla = true
    private init() { m.pathUpdateHandler = { [weak self] p in self?.paalla = p.status == .satisfied }; m.start(queue: DispatchQueue(label: "sanelu.verkko")) }
}

struct Tulos { var raaka: String; var teksti: String; var lahde: String; var syy: String? }

/// Yhden sanelun kulku: ääni tallessa levyllä koko ajan, pilvi puheen aikana, varamalli jos pilvi ei vastaa.
final class Sanelu {
    let id: String, alku = Date()
    private let jono = DispatchQueue(label: "sanelu.istunto")
    private var kaikki = Data(), puskuri = Data(), huippu: Float = 0
    private let levy: FileHandle?
    let raakaUrl: URL
    private var pilvi: PilviYhteys?
    private let sanat = Sanasto.yhteinen.mallille
    private var kesto_ = 0.0
    var kesto: Double { jono.sync { max(kesto_, Double(kaikki.count) / 32000) } }
    var taso: ((Float) -> Void)?

    init(pakotaPaikallinen: Bool = false) {
        let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.dateFormat = "yyyy-MM-dd_HH-mm-ss-SSS"
        id = f.string(from: alku)
        raakaUrl = Polut.aanet.appendingPathComponent("\(id).pcm")
        FileManager.default.createFile(atPath: raakaUrl.path, contents: nil)
        levy = try? FileHandle(forWritingTo: raakaUrl)
        if !pakotaPaikallinen, !Asetukset.yhteinen.t.vainPaikallinen, Verkko.yhteinen.paalla { pilvi = PilviYhteys(sanat: sanat) }
        if pilvi == nil { Paikallinen.yhteinen.lataaValmiiksi() }
        else { DispatchQueue.global().asyncAfter(deadline: .now() + 1.6) { [weak self] in if let p = self?.pilvi, p.onkoJumissa { Paikallinen.yhteinen.lataaValmiiksi() } } }
    }
    var kayttaaPilvea: Bool { pilvi.map { !$0.onkoJumissa } ?? false }

    func syota(_ d: Data) {
        jono.async { [self] in
            kaikki.append(d); puskuri.append(d); try? levy?.write(contentsOf: d)
            let r = Self.rms(d); huippu = max(huippu, r); taso?(r)
            if kaikki.count < 32000 { return }      // ensimmäinen sekunti odottaa, jotta vahinkopainallus (⌘C) ei lähetä ääntä
            while puskuri.count >= 3200 { pilvi?.syota(Data(puskuri.prefix(3200))); puskuri = Data(puskuri.dropFirst(3200)) }
        }
    }
    static func rms(_ d: Data) -> Float {
        d.withUnsafeBytes { let a = $0.bindMemory(to: Int16.self); guard a.count > 0 else { return 0 }; var s: Float = 0; for x in a { let f = Float(x) / 32768; s += f * f }; return (s / Float(a.count)).squareRoot() }
    }

    func peru() { pilvi?.peru(); jono.sync { try? levy?.close() }; vapauta() }
    func vapauta() { taso = nil; jono.async { self.kesto_ = Double(self.kaikki.count) / 32000; self.kaikki = Data(); self.puskuri = Data() } }

    func viimeistele() async throws -> Tulos {
        let (loppu, data, h): (Data, Data, Float) = jono.sync { try? levy?.close(); return (puskuri + Data(count: 3200), kaikki, huippu) }
        guard data.count > 6400, h > 0.0025 else { pilvi?.peru(); throw TunnistusVirhe.eiPuhetta }
        var syy = T("Ei nettiä", "No internet"), alkuVirhe: Error?
        if let p = pilvi {
            if p.onkoJumissa && !p.onkoVirhe { p.peru(); syy = T("Pilvi ei vastannut", "Cloud did not answer") }
            else {
                do {
                    let r = try await p.viimeistele(loppu, aika: Double(data.count) / 32000 > 60 ? 4 : 2.5)
                    guard !r.isEmpty else { throw TunnistusVirhe.eiPuhetta }
                    return Tulos(raaka: r, teksti: Siistija.kaikki(r), lahde: "pilvi", syy: nil)
                } catch TunnistusVirhe.eiPuhetta { throw TunnistusVirhe.eiPuhetta }
                catch { syy = error.localizedDescription; alkuVirhe = error }
            }
        } else if Asetukset.yhteinen.t.vainPaikallinen { syy = "" } else if Asetukset.avain() == nil { syy = TunnistusVirhe.eiAvainta.localizedDescription }
        // Ilman varamallia kerrotaan oikea syy (esim. avain ei kelpaa), ei sitä, että malli puuttuu.
        if !Paikallinen.yhteinen.onko, !Asetukset.yhteinen.t.vainPaikallinen { throw alkuVirhe ?? (Asetukset.avain() == nil ? TunnistusVirhe.eiAvainta : TunnistusVirhe.eiYhteytta(syy)) }
        let r = try await Paikallinen.yhteinen.tunnista(data, sanat: sanat)
        guard !r.isEmpty else { throw TunnistusVirhe.eiPuhetta }
        return Tulos(raaka: r, teksti: Siistija.kaikki(r), lahde: "paikallinen", syy: syy)
    }

    /// Valmiin äänen tunnistus uudelleen (historiasta tai keskeytyneestä sanelusta). Pilveen ääni syötetään suoraan, ei puheen tahdissa.
    static func uudelleen(_ data: Data, paikallinen: Bool) async throws -> Tulos {
        let sanat = Sanasto.yhteinen.mallille
        if !paikallinen, Verkko.yhteinen.paalla, let p = PilviYhteys(sanat: sanat) {
            var i = 0
            while i < data.count { p.syota(data.subdata(in: i..<min(i + 32000, data.count))); i += 32000 }
            do {
                let r = try await p.viimeistele(Data(count: 3200), aika: 15 + Double(data.count) / 320000)
                if r.isEmpty { throw TunnistusVirhe.eiPuhetta }
                return Tulos(raaka: r, teksti: Siistija.kaikki(r), lahde: "pilvi", syy: nil)
            } catch { if !Paikallinen.yhteinen.onko { throw error } }
        }
        let r = try await Paikallinen.yhteinen.tunnista(data, sanat: sanat)
        guard !r.isEmpty else { throw TunnistusVirhe.eiPuhetta }
        return Tulos(raaka: r, teksti: Siistija.kaikki(r), lahde: "paikallinen", syy: nil)
    }
}
