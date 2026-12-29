import AppKit
import AVFoundation
import Combine

final class Sanelija: ObservableObject {
    static let yhteinen = Sanelija()
    enum Tila: Equatable { case valmis, aanittaa, kasittelee, viesti(String, Bool) }
    @Published private(set) var tila: Tila = .valmis
    @Published private(set) var tasot = [Float](repeating: 0, count: 26)
    @Published private(set) var alku = Date()
    @Published private(set) var kasivapaa = false
    @Published private(set) var varalla = false
    private var aani = Aani()
    let nappaimet = Nappaimet()
    private var nykyinen: Sanelu?
    private var jono: Task<Void, Never>?
    private var kesken = 0
    private var ohitaYlos = false
    private var viimeksiAanta = Date(), viimeksiPuskuri = Date(), uusiaYrityksia = 0
    private var ajastin: Timer?
    private var viestiNro = 0
    var kaytossa = false { didSet { objectWillChange.send() } }

    func kytke() {
        nappaimet.alas = { [weak self] in self?.alas() ?? false }
        nappaimet.ylos = { [weak self] k in self?.ylos(k) }
        nappaimet.vaihda = { [weak self] in self?.vaihda() }
        nappaimet.peru = { [weak self] in self?.peru() }
        nappaimet.pikanappain = { [weak self] in self?.pikanappain() }
        nappaimet.kaynnista()
    }

    // MARK: näppäimet
    private func alas() -> Bool {
        guard kaytossa else { return false }
        if nykyinen != nil { ohitaYlos = true; if kasivapaa { lopeta(); return true } } else { ohitaYlos = false; aloita(kasivapaa: false) }
        return false
    }
    private func ylos(_ kesto: Double) {
        if ohitaYlos { ohitaYlos = false; return }
        guard nykyinen != nil else { return }
        if kesto < 0.3 { if Asetukset.yhteinen.t.nopeaPainallus { kasivapaa = true } else if let s = nykyinen { hylkaa(s); asetaTila(kesken > 0 ? .kasittelee : .valmis) } } else { lopeta() }
    }
    func vaihda() { guard kaytossa else { return }; if nykyinen != nil { lopeta() } else { aloita(kasivapaa: true) } }
    private func pikanappain() { if let s = nykyinen, !kasivapaa { hylkaa(s); asetaTila(kesken > 0 ? .kasittelee : .valmis) } }

    // MARK: sanelu
    private func aloita(kasivapaa k: Bool) {
        guard Testit.kaynnissa || AVCaptureDevice.authorizationStatus(for: .audio) == .authorized else { nayta(T("Salli mikrofoni asetuksista", "Allow the microphone in Settings"), false); AppOhjain.yhteinen?.avaaIkkuna(.asetukset); return }
        let s = Sanelu(); nykyinen = s; kasivapaa = k; alku = Date(); viimeksiAanta = Date(); viimeksiPuskuri = Date(); uusiaYrityksia = 0; varalla = !s.kayttaaPilvea
        tasot = [Float](repeating: 0, count: tasot.count)
        s.taso = { [weak self, weak s] r in DispatchQueue.main.async { guard let self, let s, self.nykyinen === s else { return }; self.viimeksiPuskuri = Date(); self.tasot.removeFirst(); self.tasot.append(r); if r > 0.004 { self.viimeksiAanta = Date() } } }
        asetaTila(.aanittaa); nappaimet.escKayttoon(true)
        kaynnistaAani(s, merkki: true)
        ajastin?.invalidate()
        ajastin = Timer.scheduledTimer(withTimeInterval: 0.5, repeats: true) { [weak self, weak s] _ in
            guard let self, let s, self.nykyinen === s else { return }
            let kesto = Date().timeIntervalSince(self.alku)
            self.varalla = !s.kayttaaPilvea && kesto > 0.4
            if Date().timeIntervalSince(self.viimeksiPuskuri) > 2.5 { self.aaniKatkesi(s); return }
            // Unohtunut äänitys: teksti vain historiaan, ei siihen ohjelmaan, joka sattuu olemaan auki.
            if self.kasivapaa, Date().timeIntervalSince(self.viimeksiAanta) > 60 || kesto > 1800 { self.lopeta(liita: false) }
        }
    }
    private func kaynnistaAani(_ s: Sanelu, merkki: Bool) {
        let a = Aani(); aani = a
        a.aloita(alkoi: { if merkki { DispatchQueue.main.async { Merkkiaani.aloita() } } }, saaja: { s.syota($0) }, virhe: { [weak self] v in DispatchQueue.main.async { if let self, self.nykyinen === s { if s.kesto < 0.5 { self.hylkaa(s); self.nayta(v, false) } else { self.lopeta() } } } })
    }
    /// Mikrofoni lakkasi antamasta ääntä, esim. AirPodsit otettiin pois: jatketaan Macin oletusmikrofonilla.
    private func aaniKatkesi(_ s: Sanelu) {
        uusiaYrityksia += 1; loki("mikrofoni hiljeni, yritys \(uusiaYrityksia)")
        guard uusiaYrityksia <= 2 else { if s.kesto > 0.5 { lopeta() } else { hylkaa(s); nayta(T("Mikrofoni ei vastaa", "The microphone does not respond"), false) }; return }
        aani.lopeta {}; viimeksiPuskuri = Date(); kaynnistaAani(s, merkki: false)
    }

    func lopeta(liita: Bool = true) {
        guard let s = nykyinen else { return }
        nykyinen = nil; ajastin?.invalidate(); nappaimet.escKayttoon(false); kasivapaa = false; kesken += 1
        asetaTila(.kasittelee)
        let a = aani, edellinen = jono, kohde = Liitos.kohde()
        jono = Task { @MainActor in
            try? await Task.sleep(nanoseconds: 120_000_000)     // viimeinen tavu mukaan, vaikka näppäin nousee hieman aikaisin
            Merkkiaani.lopeta(); let loppu = Date()
            await withCheckedContinuation { (j: CheckedContinuation<Void, Never>) in
                var kerran = false; let jatka = { DispatchQueue.main.async { if !kerran { kerran = true; j.resume() } } }
                a.lopeta(jatka); DispatchQueue.main.asyncAfter(deadline: .now() + 3, execute: jatka)      // jumittunut mikrofoni ei saa jumittaa sanelua
            }
            let r: Result<Tulos, Error>
            do { r = .success(try await s.viimeistele()) } catch { r = .failure(error) }
            await edellinen?.value          // peräkkäiset sanelut liitetään puhumisjärjestyksessä
            await self.valmis(s, r, Date().timeIntervalSince(loppu), liita, kohde)
        }
    }

    @MainActor private func valmis(_ s: Sanelu, _ r: Result<Tulos, Error>, _ odotus: Double, _ liita: Bool, _ kohde: pid_t?) async {
        let kesto = s.kesto; s.vapauta()
        func kirjaa(_ teksti: String, _ raaka: String, _ lahde: String) { Historia.yhteinen.lisaa(Merkinta(id: s.id, aika: s.alku, kesto: kesto, teksti: teksti, raaka: raaka, lahde: lahde, odotus: odotus)); pakkaa(s, sailyta: lahde == "virhe") }
        switch r {
        case .success(let t) where !t.teksti.isEmpty:
            kirjaa(t.teksti, t.raaka, t.lahde)
            let a = Asetukset.yhteinen.t
            let liitetty = liita ? await Liitos.liita(t.teksti + (a.valilyontiPeraan && !a.lahetaEnterilla ? " " : ""), kohde: kohde) : false
            if liitetty, a.lahetaEnterilla { await Liitos.enter() }
            kesken -= 1
            if !liita { nayta(T("Sanelu päättyi: teksti on saneluissa", "Dictation ended: text is in Dictations"), true) }
            else if !liitetty { nayta(T("Teksti on leikepöydällä: ⌘V", "Text is on the clipboard: ⌘V"), true) }
            else if t.lahde == "paikallinen", !Asetukset.yhteinen.t.vainPaikallinen { loki("varamalli käytössä: \(t.syy ?? "")"); nayta((t.syy ?? "") + T(": oman koneen malli", ": used the model on this Mac"), true) }
            else { palaa() }
        case .failure(TunnistusVirhe.eiPuhetta), .success:
            kesken -= 1
            if kesto < 1.5 { try? FileManager.default.removeItem(at: s.raakaUrl) } else { kirjaa("", "", "hiljainen") }      // ääni jää talteen, jos puhetta sittenkin oli
            nayta(TunnistusVirhe.eiPuhetta.localizedDescription, false)
        case .failure(let e):
            kesken -= 1; loki("sanelu \(s.id): \(e.localizedDescription)")
            kirjaa("", "", "virhe"); Merkkiaani.virhe(); nayta((e as? TunnistusVirhe).map { v in if case .eiYhteytta = v { return T("Ei yhteyttä, ääni on tallessa", "No connection, audio is saved") } else { return v.localizedDescription } } ?? T("Ei onnistunut", "Failed"), false)
        }
    }
    private func pakkaa(_ s: Sanelu, sailyta: Bool = false) { let u = s.raakaUrl
        if Asetukset.yhteinen.t.aanetPaivia == 0, !sailyta { try? FileManager.default.removeItem(at: u); return }
        DispatchQueue.global(qos: .utility).async { _ = AaniTiedosto.pakkaa(raaka: u, kohde: u.deletingPathExtension().appendingPathExtension("m4a")) } }

    /// Esc: mitään ei liitetä, mutta yli sekunnin sanelu jää historiaan, josta sen voi vielä palauttaa.
    func peru() {
        guard let s = nykyinen else { return }
        let k = s.kesto
        hylkaa(s, poista: k < 1)
        if k >= 1 { Historia.yhteinen.lisaa(Merkinta(id: s.id, aika: s.alku, kesto: k, teksti: "", raaka: "", lahde: "peruttu", odotus: 0)); DispatchQueue.global().asyncAfter(deadline: .now() + 0.5) { self.pakkaa(s) } }
        nayta(T("Peruttu", "Cancelled"), true)
    }
    private func hylkaa(_ s: Sanelu, poista: Bool = true) {
        nykyinen = nil; kasivapaa = false; ajastin?.invalidate(); nappaimet.escKayttoon(false)
        aani.lopeta { s.peru(); if poista { try? FileManager.default.removeItem(at: s.raakaUrl) } }
    }

    // MARK: tila
    private func asetaTila(_ t: Tila) { viestiNro += 1; tila = t }
    private func palaa() { if nykyinen == nil { asetaTila(kesken > 0 ? .kasittelee : .valmis) } }
    func nayta(_ s: String, _ ok: Bool) {
        guard nykyinen == nil else { return }
        asetaTila(.viesti(s, ok)); let n = viestiNro
        DispatchQueue.main.asyncAfter(deadline: .now() + 2.2) { if self.viestiNro == n { self.palaa() } }
    }

    func testitila(_ t: Tila, _ k: Bool) { tila = t; kasivapaa = k; alku = Date().addingTimeInterval(-14); tasot = (0..<tasot.count).map { i in 0.01 + 0.09 * abs(sin(Float(i) * 0.9)) } }

    // MARK: historia
    func tunnistaUudelleen(_ m: Merkinta) {
        guard let u = Historia.aani(m.id) else { return }
        Task { @MainActor in
            guard let d = AaniTiedosto.lue(u) else { return }
            do {
                let t = try await Sanelu.uudelleen(d, paikallinen: Asetukset.yhteinen.t.vainPaikallinen)
                Historia.yhteinen.lisaa(Merkinta(id: m.id, aika: m.aika, kesto: Double(d.count) / 32000, teksti: t.teksti, raaka: t.raaka, lahde: t.lahde, odotus: 0))
                if Asetukset.yhteinen.t.aanetPaivia == 0 { try? FileManager.default.removeItem(at: u); return }
                if u.pathExtension == "pcm" { DispatchQueue.global(qos: .utility).async { _ = AaniTiedosto.pakkaa(raaka: u, kohde: u.deletingPathExtension().appendingPathExtension("m4a")) } }
            } catch { nayta(error.localizedDescription, false) }
        }
    }
    func palautaKeskeytyneet() {
        for id in Historia.yhteinen.keskenJaaneet() {
            let u = Polut.aanet.appendingPathComponent("\(id).pcm")
            let koko = ((try? FileManager.default.attributesOfItem(atPath: u.path)[.size]) as? Int) ?? 0
            guard koko > 32000 else { try? FileManager.default.removeItem(at: u); continue }
            let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.dateFormat = "yyyy-MM-dd_HH-mm-ss-SSS"
            let m = Merkinta(id: id, aika: f.date(from: id) ?? Date(), kesto: Double(koko) / 32000, teksti: "", raaka: "", lahde: "virhe", odotus: 0)
            loki("palautetaan keskeytynyt sanelu \(id)"); Historia.yhteinen.lisaa(m); tunnistaUudelleen(m)
        }
    }
}
