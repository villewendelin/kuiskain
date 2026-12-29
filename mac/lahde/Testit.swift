import AppKit
import SwiftUI

/// Komentoriviltä ajettavat tarkistukset: sama koodi kuin sovelluksessa, äänen lähteenä tiedosto.
enum Testit {
    static var kaynnissa = false, lahde: ((@escaping () -> Void, @escaping (Data) -> Void, @escaping () -> Bool) -> Void)?
    static var hylkaykset = 0       // montako mikrofonin käynnistystä hylätään (vikatilan testi)
    static let t0 = Date()
    static func rivi(_ s: String) { print(String(format: "  %5.2f s  ", Date().timeIntervalSince(t0)) + s) }
    static func liitetty(_ s: String) { rivi("LIITETTY: \(s)|") }

    /// Koko kulku simuloiduilla näppäimillä. Ääni tulee tiedostoista, leikepöytä on testin oma.
    static func nappainkulku(_ t: [String]) -> Never {
        kaynnissa = true; let app = NSApplication.shared; app.setActivationPolicy(.prohibited)
        Asetukset.yhteinen.t.aanimerkit = false
        let lp = NSPasteboard(name: NSPasteboard.Name("kuiskain-testi")); lp.clearContents(); lp.setString("VANHA", forType: .string)
        var nro = 0, mykka = false
        lahde = { alkoi, saaja, loppu in
            let d = AaniTiedosto.lue(URL(fileURLWithPath: t[nro % t.count]))!; nro += 1; let m = mykka; mykka = false
            Thread.detachNewThread { var i = 0; let a = Date(); alkoi()
                while !loppu() { if m, i > 32000 { usleep(50_000); if loppu() { break }; continue }
                    saaja(i < d.count ? d.subdata(in: i..<min(i + 1024, d.count)) : Data(count: 1024)); i += 1024
                    let k = Double(i) / 32000 - Date().timeIntervalSince(a); if k > 0 { usleep(UInt32(k * 1e6)) } } }
        }
        let s = Sanelija.yhteinen, n = s.nappaimet; s.kytke(); s.kaytossa = true
        let seuranta = s.$tila.removeDuplicates().sink { rivi("tila: \($0)") }
        let pn = Asetukset.yhteinen.t.pitonappain
        func cmd(_ alas: Bool, _ aika: TimeInterval? = nil) { let e = CGEvent(keyboardEventSource: nil, virtualKey: pn.koodi, keyDown: alas)!; e.type = .flagsChanged; e.flags = alas ? CGEventFlags(rawValue: pn.cgLippu.rawValue | UInt64(pn.bitti)) : []; e.timestamp = UInt64((aika ?? ProcessInfo.processInfo.systemUptime) * 1e9); n.tapahtuma(NSEvent(cgEvent: e)!) }
        func nappi(_ k: CGKeyCode, oma: Bool = false) { let e = CGEvent(keyboardEventSource: nil, virtualKey: k, keyDown: true)!; e.flags = .maskCommand; e.timestamp = UInt64(ProcessInfo.processInfo.systemUptime * 1e9); if oma { e.setIntegerValueField(.eventSourceUserData, value: Liitos.tunnus) }; n.tapahtuma(NSEvent(cgEvent: e)!) }
        func odota(_ x: Double) { RunLoop.main.run(until: Date().addingTimeInterval(x)) }
        func otsikko(_ o: String) { print("## \(o)") }
        otsikko("pohjassa pito, uusi painallus 0,05 s päästä ja oma liitos sen aikana"); cmd(true); odota(3.8); cmd(false); odota(0.05); cmd(true); odota(0.5); nappi(9, oma: true); odota(2.2); cmd(false); odota(2.8)
        rivi("leikepöytä nyt: \(lp.string(forType: .string) ?? "-")")
        otsikko("nopea painallus päälle, toinen pois"); cmd(true); odota(0.1); cmd(false); odota(3.6); rivi("kasivapaa \(s.kasivapaa)"); cmd(true); odota(0.1); cmd(false); odota(1.5)
        otsikko("pitonäppäin osana pikanäppäintä"); cmd(true); odota(0.2); nappi(8); odota(0.1); cmd(false); odota(0.8)
        otsikko("pikanäppäin päälle ja pois, kun pitonäppäin on sen osa")
        cmd(true); odota(0.15); n.vaihtopainallus(); cmd(false); odota(2.5); rivi("päällä: \(s.tila == .aanittaa)"); cmd(true); odota(0.15); n.vaihtopainallus(); cmd(false); odota(2); rivi("pois: \(s.tila != .aanittaa)")
        otsikko("Esc kesken sanelun"); cmd(true); odota(2); s.peru(); cmd(false); odota(0.8)
        otsikko("mikrofoni irtoaa 1 s kohdalla"); mykka = true; cmd(true); odota(8); cmd(false); odota(2.5)
        rivi("leikepöytä lopuksi: \(lp.string(forType: .string) ?? "-")"); print("## historia"); for m in Historia.yhteinen.rivit.reversed() { print("  \(m.lahde) \(String(format: "%.1f", m.kesto)) s: \(m.teksti)") }
        print("## äänet:", ((try? FileManager.default.contentsOfDirectory(atPath: Polut.aanet.path)) ?? []).sorted().joined(separator: " ")); _ = seuranta; Paikallinen.yhteinen.vapauta(); exit(0)
    }
    static func aja(_ a: [String]) -> Never {
        _ = Verkko.yhteinen; usleep(200_000)
        switch a[0] {
        case "--sanele":        // --sanele [tahti] tiedosto...  (tahti 1 = puheen nopeus)
            let tahti = Double(a[1]) ?? 1
            Task {
                for p in a.dropFirst(2) {
                    guard let d = AaniTiedosto.lue(URL(fileURLWithPath: p)) else { print("EI AUKEA \(p)"); continue }
                    let s = Sanelu(); var i = 0
                    let t0 = Date()
                    while i < d.count { s.syota(d.subdata(in: i..<min(i + 1024, d.count))); i += 1024; let k = Double(i) / 32000 / tahti - Date().timeIntervalSince(t0); if k > 0 { try? await Task.sleep(nanoseconds: UInt64(k * 1e9)) } }
                    let t = Date()
                    do { let r = try await s.viimeistele(); print(String(format: "%@ | %.1f s ääntä | odotus %.2f s | %@%@", (p as NSString).lastPathComponent, Double(d.count) / 32000, Date().timeIntervalSince(t), r.lahde, r.syy.map { " (\($0))" } ?? "")); print("  raaka: \(r.raaka)\n  valmis: \(r.teksti)") }
                    catch { print(String(format: "%@ | odotus %.2f s | VIRHE %@", (p as NSString).lastPathComponent, Date().timeIntervalSince(t), error.localizedDescription)) }
                    if !FileManager.default.fileExists(atPath: s.raakaUrl.path) { print("  ÄÄNI PUUTTUU LEVYLTÄ") }
                    _ = AaniTiedosto.pakkaa(raaka: s.raakaUrl, kohde: s.raakaUrl.deletingPathExtension().appendingPathExtension("m4a"))
                }
                Paikallinen.yhteinen.vapauta(); exit(0)
            }
            RunLoop.main.run(); exit(0)
        case "--nappaimet": nappainkulku(Array(a.dropFirst()))
        case "--mikki":         // --mikki [kierroksia] [hylkäyksiä]: käynnistysviive; ääntä ei tallenneta eikä lähetetä
            print("mikrofoni:", Aani.valittu()?.localizedName ?? "-")
            for _ in 0..<(a.count > 1 ? Int(a[1]) ?? 3 : 3) {
                hylkaykset = a.count > 2 ? Int(a[2]) ?? 0 : 0
                let a = Aani(), t = Date(); var eka = -1.0, tavuja = 0; let v = DispatchSemaphore(value: 0)
                a.aloita(alkoi: { eka = Date().timeIntervalSince(t) }, saaja: { tavuja += $0.count }, virhe: { print("virhe", $0) })
                RunLoop.main.run(until: Date().addingTimeInterval(1.2)); a.lopeta { v.signal() }; v.wait()
                print(String(format: "ensimmäinen ääni %.0f ms, ääntä yhteensä %.2f s / 1.2 s", eka * 1000, Double(tavuja) / 32000)); usleep(600_000)
            }
            exit(0)
        case "--avain":         // kokeilee tallennettua avainta; avain ei näy tulosteessa
            Task { let v = await PilviYhteys.kokeile(); print(v.map { "HYLÄTTY: \($0.localizedDescription)" } ?? "KELPAA"); exit(0) }
            RunLoop.main.run(); exit(0)
        case "--lataa":         // mallin lataus osoitteesta KUISKAIN_MALLI
            let l = Lataus.yhteinen; var edellinen = -1
            let t = l.$tila.sink { x in if case .lataa(let o) = x { let p = Int(o * 4); if p != edellinen { edellinen = p; rivi("lataa \(p * 25) %") } } else { rivi("\(x)") }; if x == .valmis { exit(0) }; if case .virhe = x { exit(3) } }
            l.aloita(); RunLoop.main.run(); _ = t; exit(0)
        case "--siisti":        // rivit vakiosyötteestä
            while let r = readLine() { print(Siistija.kaikki(r)) }
            exit(0)
        case "--kuvat":         // näkymät PNG-tiedostoiksi kansioon
            let app = NSApplication.shared; app.setActivationPolicy(.prohibited)
            let k = URL(fileURLWithPath: a[1]); try? FileManager.default.createDirectory(at: k, withIntermediateDirectories: true)
            func kuva<V: View>(_ n: String, _ v: V, _ w: CGFloat, _ h: CGFloat, tumma: Bool = false) {
                let i = AktiivinenIkkuna(contentRect: NSRect(x: 0, y: 0, width: w, height: h), styleMask: [.titled], backing: .buffered, defer: false); i.appearance = NSAppearance(named: tumma ? .darkAqua : .aqua)
                let hv = NSHostingView(rootView: v.environment(\.controlActiveState, .key).frame(width: w, height: h).background(Color(nsColor: .windowBackgroundColor))); i.contentView = hv; hv.layoutSubtreeIfNeeded(); RunLoop.main.run(until: Date().addingTimeInterval(0.6))
                guard let b = hv.bitmapImageRepForCachingDisplay(in: hv.bounds) else { return }; hv.cacheDisplay(in: hv.bounds, to: b)
                try? b.representation(using: .png, properties: [:])?.write(to: k.appendingPathComponent(n + ".png"))
            }
            for kieli in ["fi", "en"] {
                Asetukset.yhteinen.t.kayttoliittyma = kieli; Asetukset.yhteinen.t.kieli = kieli
                for tumma in [false, true] {
                    let p = kieli + (tumma ? "_tumma_" : "_")
                    for v in 1...3 { kuva(p + "kayttoonotto\(v)", Kayttoonotto(vaihe: v), 720, 600, tumma: tumma) }
                    kuva(p + "sanelut", SanelutNakyma(), 720, 520, tumma: tumma); kuva(p + "sanasto", SanastoNakyma(), 720, 520, tumma: tumma); kuva(p + "asetukset", AsetusNakyma(), 720, 1900, tumma: tumma)
                }
                for (n, t, kv) in [("pikku_valmis", Sanelija.Tila.valmis, false), ("pikku_aanittaa", .aanittaa, false), ("pikku_kasivapaa", .aanittaa, true), ("pikku_kasittelee", .kasittelee, false), ("pikku_viesti", .viesti(T("Pilvi ei vastannut: oman koneen malli", "Cloud did not answer: used the model on this Mac"), true), false), ("pikku_virhe", .viesti(TunnistusVirhe.eiPuhetta.localizedDescription, false), false)] {
                    Sanelija.yhteinen.testitila(t, kv); let z = PikkuNakyma.koko(t, kasivapaa: kv); kuva(kieli + "_" + n, PikkuNakyma(), z.width, z.height)
                }
                if let m = Historia.yhteinen.rivit.first { kuva(kieli + "_korjaus", KorjausNakyma(m: m), 520, 330) }
            }
            exit(0)
        default: print("tuntematon: \(a[0])"); exit(2)
        }
    }
}

/// Kuvissa ikkuna näyttää aktiiviselta, vaikka se ei ole ruudulla: muuten päällä olevat kytkimet piirtyvät harmaina.
private final class AktiivinenIkkuna: NSWindow {
    override var isKeyWindow: Bool { true }
    override var isMainWindow: Bool { true }
    @objc var hasKeyAppearance: Bool { true }
    @objc var hasMainAppearance: Bool { true }
}
