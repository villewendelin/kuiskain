import AppKit
import ApplicationServices

enum Liitos {
    static var lupa: Bool { Testit.kaynnissa || AXIsProcessTrusted() }

    static let tunnus: Int64 = 0x534E4C55       // omat näppäintapahtumat tunnistetaan tästä
    private(set) static var liitoksia: UInt32 = 0
    private static var alkuperainen: [NSPasteboardItem]?, merkki = -1, viimeksi = Date.distantPast

    /// Enter tekstin perään, jolloin viesti lähtee heti.
    @MainActor static func enter() async {
        try? await Task.sleep(nanoseconds: 180_000_000)      // kohdeohjelma ehtii liittää tekstin ensin
        liitoksia += 1
        if Testit.kaynnissa { Testit.rivi("ENTER"); return }
        let s = CGEventSource(stateID: .privateState)
        for alas in [true, false] { let e = CGEvent(keyboardEventSource: s, virtualKey: 36, keyDown: alas); e?.flags = []; e?.setIntegerValueField(.eventSourceUserData, value: tunnus); e?.post(tap: .cghidEventTap) }
    }

    /// Ohjelma, johon käyttäjä juuri nyt kirjoittaa. nil, kun etualalla on Kuiskain itse.
    static func kohde() -> pid_t? { let p = NSWorkspace.shared.frontmostApplication?.processIdentifier; return p == getpid() ? nil : p }

    /// Liittää tekstin kursorin kohtaan ja palauttaa lopuksi leikepöydän entisen sisällön. false = teksti jäi leikepöydälle.
    /// Peräkkäiset liitokset odottavat, että kohdeohjelma on ehtinyt lukea edellisen.
    /// alku = ohjelma, joka oli auki sanelun loppuessa. Jos auki on jo toinen, teksti jää leikepöydälle eikä mene väärään paikkaan.
    @MainActor @discardableResult static func liita(_ teksti: String, kohde alku: pid_t? = nil) async -> Bool {
        let odota = 0.5 - Date().timeIntervalSince(viimeksi)
        if odota > 0 { try? await Task.sleep(nanoseconds: UInt64(odota * 1e9)) }
        let lp = Testit.kaynnissa ? NSPasteboard(name: NSPasteboard.Name("kuiskain-testi")) : .general
        let nyt = kohde(), vaihtui = !Testit.kaynnissa && alku != nil && nyt != nil && alku != nyt
        guard lupa, !vaihtui else { lp.clearContents(); lp.setString(teksti, forType: .string); return false }
        if alkuperainen == nil || lp.changeCount != merkki { alkuperainen = (lp.pasteboardItems ?? []).map { v in let u = NSPasteboardItem(); for t in v.types { if let d = v.data(forType: t) { u.setData(d, forType: t) } }; return u } }
        let uusi = NSPasteboardItem(); uusi.setString(teksti, forType: .string)
        uusi.setData(Data(), forType: NSPasteboard.PasteboardType("org.nspasteboard.TransientType"))
        lp.clearContents(); lp.writeObjects([uusi])
        merkki = lp.changeCount; viimeksi = Date(); liitoksia += 1; let oma = merkki
        let s = CGEventSource(stateID: .privateState)
        if Testit.kaynnissa { Testit.liitetty(teksti) } else { for alas in [true, false] {
            let e = CGEvent(keyboardEventSource: s, virtualKey: 9, keyDown: alas); e?.flags = .maskCommand; e?.setIntegerValueField(.eventSourceUserData, value: tunnus); e?.post(tap: .cghidEventTap)
        } }
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) {
            guard merkki == oma else { return }      // uudempi liitos hoitaa palautuksen
            if lp.changeCount == oma { lp.clearContents(); if let a = alkuperainen, !a.isEmpty { lp.writeObjects(a) } }
            alkuperainen = nil
        }
        return true
    }
}
