import AppKit
import SwiftUI
import AVFoundation
import ServiceManagement

final class AppOhjain: NSObject, NSApplicationDelegate, NSMenuDelegate, NSWindowDelegate {
    static var yhteinen: AppOhjain?
    private var valikko: NSStatusItem!, ikkuna: NSWindow?, pikku: Pikkuikkuna!, tilaukset: [Any] = []
    private let ikkunatila = Ikkunatila(); private var siivous: Timer?

    func applicationDidFinishLaunching(_ n: Notification) {
        Self.yhteinen = self
        let omat = NSRunningApplication.runningApplications(withBundleIdentifier: Bundle.main.bundleIdentifier ?? "-")
        if omat.count > 1 { omat.first { $0 != .current }?.activate(); NSApp.terminate(nil); return }
        guard vaarastaPaikasta() == false else { NSApp.terminate(nil); return }
        _ = Verkko.yhteinen
        valikko = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        valikko.button?.image = kuvake("mic"); let m = NSMenu(); m.delegate = self; valikko.menu = m
        teePaavalikko()
        pikku = Pikkuikkuna()
        Sanelija.yhteinen.kytke()
        tilaukset.append(Sanelija.yhteinen.$tila.sink { [weak self] t in self?.valikko.button?.image = self?.kuvake(t == .aanittaa ? "mic.fill" : "mic"); self?.valikko.button?.contentTintColor = t == .aanittaa ? .systemRed : nil })
        tilaukset.append(Asetukset.yhteinen.$t.removeDuplicates { $0.pitonappain == $1.pitonappain && $0.pikanappain == $1.pikanappain }.dropFirst().sink { _ in DispatchQueue.main.async { Sanelija.yhteinen.nappaimet.paivitaValinnat() } })
        tilaukset.append(Asetukset.yhteinen.$t.map(\.kayttoliittyma).removeDuplicates().dropFirst().sink { [weak self] _ in DispatchQueue.main.async { self?.teePaavalikko() } })
        Luvat.yhteinen.muuttui = { [weak self] in Sanelija.yhteinen.nappaimet.kaynnista(); self?.paivitaKaytto() }
        Luvat.yhteinen.seuraa()
        paivitaKaytto()
        if !Asetukset.yhteinen.t.kayttoonotettu || !Luvat.yhteinen.kaikki { avaaIkkuna(.sanelut) }
        Historia.yhteinen.siivoa(); siivous = Timer.scheduledTimer(withTimeInterval: 6 * 3600, repeats: true) { _ in Historia.yhteinen.siivoa() }; Paivitykset.yhteinen.seuraa()
        DispatchQueue.main.asyncAfter(deadline: .now() + 2) { Sanelija.yhteinen.palautaKeskeytyneet() }
        loki("käynnistyi, versio \(Paivitykset.versio), mikrofoni \(Luvat.yhteinen.mikki), liittäminen \(Luvat.yhteinen.liitto)")
    }
    /// Levykuvasta tai latauskansiosta ajettuna Macin luvat eivät pysy, joten pyydetään siirtämään sovellus ensin.
    private func vaarastaPaikasta() -> Bool {
        let p = Bundle.main.bundlePath
        guard p.hasPrefix("/Volumes/") || p.contains("/AppTranslocation/") else { return false }
        let a = NSAlert(); a.messageText = T("Siirrä Kuiskain ensin Ohjelmat-kansioon", "Move Kuiskain to Applications first")
        a.informativeText = T("Raahaa Kuiskain-kuvake Applications-kansioon ja avaa se sieltä.", "Drag the Kuiskain icon to the Applications folder and open it from there.")
        a.addButton(withTitle: T("Avaa Ohjelmat-kansio", "Open Applications")); NSApp.activate(ignoringOtherApps: true); a.runModal()
        NSWorkspace.shared.open(URL(fileURLWithPath: "/Applications")); return true
    }

    /// Käyttöönoton viimeisessä vaiheessa sanelua saa jo kokeilla.
    func paivitaKaytto() { Sanelija.yhteinen.kaytossa = Luvat.yhteinen.kaikki && (Asetukset.yhteinen.t.kayttoonotettu || ikkunatila.kokeilu) }
    func kokeilu(_ k: Bool) { ikkunatila.kokeilu = k; paivitaKaytto() }
    func otaKayttoon() {
        Asetukset.yhteinen.t.kayttoonotettu = true; ikkunatila.kokeilu = false
        do { try SMAppService.mainApp.register() } catch { loki("kirjautuessa: \(error)") }
        paivitaKaytto(); ikkunatila.sivu = .sanelut
    }

    private func kuvake(_ n: String) -> NSImage? { let i = NSImage(systemSymbolName: n, accessibilityDescription: "Kuiskain"); i?.isTemplate = true; return i }

    func menuNeedsUpdate(_ m: NSMenu) {
        m.removeAllItems()
        func lisaa(_ t: String, _ s: Selector?, _ k: String = "") { let i = NSMenuItem(title: t, action: s, keyEquivalent: k); i.target = self; m.addItem(i) }
        if !Asetukset.yhteinen.t.kayttoonotettu || !Luvat.yhteinen.kaikki { lisaa(T("Viimeistele käyttöönotto…", "Finish setup…"), #selector(avaa)) }
        else { lisaa(Sanelija.yhteinen.tila == .aanittaa ? T("Lopeta sanelu", "Stop dictation") : T("Aloita sanelu", "Start dictation"), #selector(vaihda)); lisaa(Pitonappain.ohje, nil) }
        if let v = Paivitykset.yhteinen.uusi { lisaa(T("Uusi versio \(v), lataa…", "New version \(v), download…"), #selector(paivita)) }
        m.addItem(.separator())
        if let v = Historia.yhteinen.rivit.first(where: { !$0.teksti.isEmpty }) { lisaa(T("Kopioi edellinen", "Copy last") + ": \(v.teksti.prefix(34))…", #selector(kopioi)) }
        lisaa(T("Sanelut ja sanojen korjaus…", "Dictations and corrections…"), #selector(avaa)); lisaa(T("Sanasto…", "Vocabulary…"), #selector(avaaSanasto)); lisaa(T("Asetukset…", "Settings…"), #selector(avaaAsetukset), ","); lisaa(T("Käyttöohje…", "User guide…"), #selector(avaaOhje))
        m.addItem(.separator()); lisaa(T("Lopeta Kuiskain", "Quit Kuiskain"), #selector(lopeta), "q")
    }
    @objc private func vaihda() { DispatchQueue.main.asyncAfter(deadline: .now() + 0.2) { Sanelija.yhteinen.vaihda() } }
    @objc private func paivita() { Paivitykset.yhteinen.avaa() }
    @objc private func kopioi() { if let v = Historia.yhteinen.rivit.first(where: { !$0.teksti.isEmpty }) { NSPasteboard.general.clearContents(); NSPasteboard.general.setString(v.teksti, forType: .string) } }
    @objc private func avaaOhje() { NSWorkspace.shared.open(URL(string: "https://github.com/\(Paivitykset.repo)/blob/main/" + T("KAYTTOOHJE.md", "GUIDE.md"))!) }
    @objc private func avaa() { avaaIkkuna(.sanelut) }
    @objc private func avaaSanasto() { avaaIkkuna(.sanasto) }
    @objc private func avaaAsetukset() { avaaIkkuna(.asetukset) }
    func applicationWillTerminate(_ n: Notification) { Paikallinen.yhteinen.vapauta() }
    @objc private func lopeta() { NSApp.terminate(nil) }

    func avaaIkkuna(_ s: Sivu) {
        ikkunatila.sivu = s
        if ikkuna == nil {
            let i = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 720, height: 600), styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
            i.title = "Kuiskain"; i.isReleasedWhenClosed = false; i.contentView = NSHostingView(rootView: PaaNakyma(i: ikkunatila)); i.center(); i.delegate = self; ikkuna = i
        }
        NSApp.setActivationPolicy(.regular); ikkuna?.makeKeyAndOrderFront(nil); NSApp.activate(ignoringOtherApps: true)
    }
    func windowWillClose(_ n: Notification) { NSApp.setActivationPolicy(.accessory) }
    func applicationShouldHandleReopen(_ a: NSApplication, hasVisibleWindows v: Bool) -> Bool { if !v { avaaIkkuna(.sanelut) }; return true }

    private func teePaavalikko() {      // ilman tätä ⌘V ja ⌘C eivät toimi sovelluksen omissa kentissä
        let p = NSMenu(), s = NSMenuItem(), m = NSMenuItem(); p.addItem(s); p.addItem(m)
        let sm = NSMenu(); s.submenu = sm
        sm.addItem(withTitle: T("Sulje ikkuna", "Close window"), action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w"); sm.addItem(withTitle: T("Lopeta Kuiskain", "Quit Kuiskain"), action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        let mm = NSMenu(title: T("Muokkaa", "Edit")); m.submenu = mm
        for (n, t, k) in [(T("Kumoa", "Undo"), Selector(("undo:")), "z"), (T("Leikkaa", "Cut"), #selector(NSText.cut(_:)), "x"), (T("Kopioi", "Copy"), #selector(NSText.copy(_:)), "c"), (T("Liitä", "Paste"), #selector(NSText.paste(_:)), "v"), (T("Valitse kaikki", "Select all"), #selector(NSText.selectAll(_:)), "a")] { mm.addItem(withTitle: n, action: t, keyEquivalent: k) }
        NSApp.mainMenu = p
    }
}

if CommandLine.arguments.count > 1, CommandLine.arguments[1].hasPrefix("--") { Testit.aja(Array(CommandLine.arguments.dropFirst())) }
let sovellus = NSApplication.shared
let ohjain = AppOhjain()
sovellus.delegate = ohjain
sovellus.setActivationPolicy(.accessory)
sovellus.run()
