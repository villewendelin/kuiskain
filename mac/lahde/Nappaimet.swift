import AppKit
import Carbon.HIToolbox

/// Näppäin, jota pidetään pohjassa sanelun ajan. Vain muokkausnäppäimiä, koska ne eivät kirjoita mitään.
enum Pitonappain: String, Codable, CaseIterable {
    case oikeaCmd, oikeaAlt, oikeaCtrl, oikeaShift, vasenCtrl, vasenAlt, fn, ei
    var koodi: UInt16 { switch self { case .oikeaCmd: 54; case .oikeaAlt: 61; case .oikeaCtrl: 62; case .oikeaShift: 60; case .vasenCtrl: 59; case .vasenAlt: 58; case .fn: 63; case .ei: .max } }
    /// Laitekohtainen bitti erottaa oikean ja vasemman näppäimen.
    var bitti: UInt { switch self { case .oikeaCmd: 0x10; case .oikeaAlt: 0x40; case .oikeaCtrl: 0x2000; case .oikeaShift: 0x4; case .vasenCtrl: 0x1; case .vasenAlt: 0x20; case .fn: 0x800000; case .ei: 0 } }
    var lippu: NSEvent.ModifierFlags { switch self { case .oikeaCmd: .command; case .oikeaAlt, .vasenAlt: .option; case .oikeaCtrl, .vasenCtrl: .control; case .oikeaShift: .shift; case .fn: .function; case .ei: [] } }
    var cgLippu: CGEventFlags { switch self { case .oikeaCmd: .maskCommand; case .oikeaAlt, .vasenAlt: .maskAlternate; case .oikeaCtrl, .vasenCtrl: .maskControl; case .oikeaShift: .maskShift; case .fn: .maskSecondaryFn; case .ei: [] } }
    var carbon: Int { switch self { case .oikeaCmd: cmdKey; case .oikeaAlt, .vasenAlt: optionKey; case .oikeaCtrl, .vasenCtrl: controlKey; case .oikeaShift: shiftKey; case .fn, .ei: 0 } }
    var nimi: String {
        switch self {
        case .oikeaCmd: T("Oikea ⌘ Command", "Right ⌘ Command"); case .oikeaAlt: T("Oikea ⌥ Option", "Right ⌥ Option"); case .oikeaCtrl: T("Oikea ⌃ Control", "Right ⌃ Control"); case .oikeaShift: T("Oikea ⇧ Shift", "Right ⇧ Shift")
        case .vasenCtrl: T("Vasen ⌃ Control", "Left ⌃ Control"); case .vasenAlt: T("Vasen ⌥ Option", "Left ⌥ Option"); case .fn: "fn 🌐"; case .ei: T("Ei mitään", "None")
        }
    }
    /// Lauseen sisällä: "Pidä oikeaa ⌘-näppäintä pohjassa".
    var lauseessa: String {
        switch self {
        case .oikeaCmd: T("oikeaa ⌘-näppäintä", "the right ⌘ key"); case .oikeaAlt: T("oikeaa ⌥-näppäintä", "the right ⌥ key"); case .oikeaCtrl: T("oikeaa ⌃-näppäintä", "the right ⌃ key"); case .oikeaShift: T("oikeaa ⇧-näppäintä", "the right ⇧ key")
        case .vasenCtrl: T("vasenta ⌃-näppäintä", "the left ⌃ key"); case .vasenAlt: T("vasenta ⌥-näppäintä", "the left ⌥ key"); case .fn: T("fn-näppäintä", "the fn key"); case .ei: ""
        }
    }
    static var ohje: String {
        let a = Asetukset.yhteinen.t
        if a.pitonappain != .ei { return T("Pidä \(a.pitonappain.lauseessa) pohjassa ja puhu.", "Hold \(a.pitonappain.lauseessa) and speak.") }
        if let p = a.pikanappain { return T("Paina \(p.nimi) ja puhu. Lopeta painamalla uudelleen.", "Press \(p.nimi) and speak. Press again to stop.") }
        return T("Valitse näppäin asetuksista.", "Choose a key in Settings.")
    }
}

/// Vapaasti valittava yhdistelmä, joka laittaa sanelun päälle ja pois.
struct Pikanappain: Codable, Equatable {
    var koodi: UInt32, muut: UInt32, nimi: String
    static let oletus = Pikanappain(koodi: UInt32(kVK_Space), muut: UInt32(optionKey), nimi: "⌥ Space")
    private static let erikoiset: [Int: String] = [kVK_Space: "Space", kVK_Return: "↩", kVK_Tab: "⇥", kVK_Delete: "⌫", kVK_ForwardDelete: "⌦", kVK_LeftArrow: "←", kVK_RightArrow: "→", kVK_UpArrow: "↑", kVK_DownArrow: "↓", kVK_Home: "↖", kVK_End: "↘", kVK_PageUp: "⇞", kVK_PageDown: "⇟"]
    private static let fnapit: [Int: Int] = [kVK_F1: 1, kVK_F2: 2, kVK_F3: 3, kVK_F4: 4, kVK_F5: 5, kVK_F6: 6, kVK_F7: 7, kVK_F8: 8, kVK_F9: 9, kVK_F10: 10, kVK_F11: 11, kVK_F12: 12, kVK_F13: 13, kVK_F14: 14, kVK_F15: 15, kVK_F16: 16, kVK_F17: 17, kVK_F18: 18, kVK_F19: 19, kVK_F20: 20]
    /// nil, jos yhdistelmä veisi muilta ohjelmilta tutun toiminnon (⌘V, ⌃C) tai merkin (⌥2 on @).
    init?(_ e: NSEvent) {
        let k = Int(e.keyCode), f = e.modifierFlags; var m = 0, n = ""
        if f.contains(.control) { m |= controlKey; n += "⌃" }; if f.contains(.option) { m |= optionKey; n += "⌥" }; if f.contains(.shift) { m |= shiftKey; n += "⇧" }; if f.contains(.command) { m |= cmdKey; n += "⌘" }
        let paat = [controlKey, optionKey, cmdKey].filter { m & $0 != 0 }.count
        guard Self.fnapit[k] != nil || paat >= 2 || (k == kVK_Space && m & (controlKey | optionKey) != 0) else { return nil }
        let merkki = Self.fnapit[k].map { "F\($0)" } ?? Self.erikoiset[k] ?? (e.characters(byApplyingModifiers: []) ?? "").uppercased()
        guard !merkki.isEmpty else { return nil }
        koodi = UInt32(k); muut = UInt32(m); nimi = n.isEmpty ? merkki : n + " " + merkki
    }
    init(koodi: UInt32, muut: UInt32, nimi: String) { self.koodi = koodi; self.muut = muut; self.nimi = nimi }
}

/// Pitonäppäin: pohjassa = sanelu, nopea painallus = päälle ja pois. Pikanäppäin: päälle ja pois. Esc: peru.
final class Nappaimet {
    /// alas palauttaa true, jos painallus lopetti käynnissä olleen sanelun.
    var alas: (() -> Bool)?, ylos: ((Double) -> Void)?, vaihda: (() -> Void)?, peru: (() -> Void)?, pikanappain: (() -> Void)?
    private var tarkkailijat: [Any] = []
    private var painettu: TimeInterval?, lopetti = false, laskuri: UInt32 = 0, omat: UInt32 = 0
    private var vaihto: EventHotKeyRef?, esc: [EventHotKeyRef] = [], kasittelija: EventHandlerRef?
    private var vahti: Timer?, valittu = Pitonappain.oikeaCmd
    private(set) var pikanappainVarattu = false       // toinen ohjelma käyttää samaa yhdistelmää

    func kaynnista() {
        tarkkailijat.forEach(NSEvent.removeMonitor); tarkkailijat = []
        let m: NSEvent.EventTypeMask = [.flagsChanged, .keyDown, .leftMouseDown]
        if let g = NSEvent.addGlobalMonitorForEvents(matching: m, handler: { [weak self] in self?.tapahtuma($0) }) { tarkkailijat.append(g) }
        if let l = NSEvent.addLocalMonitorForEvents(matching: m, handler: { [weak self] in self?.tapahtuma($0); return $0 }) { tarkkailijat.append(l) }
        if kasittelija == nil {
            var laji = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
            InstallEventHandler(GetApplicationEventTarget(), { _, e, u in
                var id = EventHotKeyID()
                GetEventParameter(e, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID), nil, MemoryLayout<EventHotKeyID>.size, nil, &id)
                let s = Unmanaged<Nappaimet>.fromOpaque(u!).takeUnretainedValue()
                if id.id == 1 { s.vaihtopainallus() } else { s.peru?() }
                return noErr
            }, 1, &laji, Unmanaged.passUnretained(self).toOpaque(), &kasittelija)
        }
        paivitaValinnat()
    }
    /// Lukee näppäimet asetuksista. tallennus = käyttäjä valitsee juuri uutta, joten vanha vapautetaan siksi ajaksi.
    func paivitaValinnat(tallennus: Bool = false) {
        if painettu != nil { keskeyta() }
        valittu = tallennus ? .ei : Asetukset.yhteinen.t.pitonappain
        if let v = vaihto { UnregisterEventHotKey(v); vaihto = nil }
        pikanappainVarattu = false
        if !tallennus, !Testit.kaynnissa, let p = Asetukset.yhteinen.t.pikanappain {
            pikanappainVarattu = RegisterEventHotKey(p.koodi, p.muut, EventHotKeyID(signature: 0x534E4C55, id: 1), GetApplicationEventTarget(), 0, &vaihto) != noErr
        }
    }
    /// Kun ⌥ on pitonäppäin ja ⌥ Space pikanäppäin, pelkkä ⌥ ehti jo aloittaa tai lopettaa sanelun ennen välilyöntiä.
    func vaihtopainallus() {
        if painettu != nil { let l = lopetti; keskeyta(); if l { return } }
        vaihda?()
    }

    /// Esc varataan vain äänityksen ajaksi, jotta se toimii muuten normaalisti muissa ohjelmissa.
    func escKayttoon(_ k: Bool) {
        if Testit.kaynnissa { return }
        if k, esc.isEmpty {
            for m in Set([0, valittu.carbon]) { var r: EventHotKeyRef?; RegisterEventHotKey(UInt32(kVK_Escape), UInt32(m), EventHotKeyID(signature: 0x534E4C55, id: 2), GetApplicationEventTarget(), 0, &r); if let r { esc.append(r) } }
        } else if !k { esc.forEach { UnregisterEventHotKey($0) }; esc = [] }
    }

    private static var nyt: TimeInterval { ProcessInfo.processInfo.systemUptime }
    private static var nappailyja: UInt32 { CGEventSource.counterForEventType(.combinedSessionState, eventType: .keyDown) }

    func tapahtuma(_ e: NSEvent) {
        if e.cgEvent?.getIntegerValueField(.eventSourceUserData) == Liitos.tunnus { return }       // oma liittäminen
        let muita = !e.modifierFlags.intersection(NSEvent.ModifierFlags([.command, .option, .control, .shift]).subtracting(valittu.lippu)).isEmpty
        if e.type == .flagsChanged {
            guard valittu != .ei, e.keyCode == valittu.koodi else { if let p = painettu, e.timestamp - p < 1.0, muita { keskeyta() }; return }
            if e.modifierFlags.rawValue & valittu.bitti != 0 { painallus(muut: muita, e.timestamp) } else { vapautus(e.timestamp) }
        } else if let p = painettu, e.timestamp - p < 1.0 {     // näppäin oli osa pikanäppäintä, esim. Command+C
            keskeyta()
        }
    }
    private func keskeyta() { painettu = nil; vahti?.invalidate(); pikanappain?() }
    private func painallus(muut: Bool, _ aika: TimeInterval) {
        guard painettu == nil, !muut else { return }
        painettu = aika; laskuri = Self.nappailyja; omat = Liitos.liitoksia; lopetti = alas?() ?? false
        vahti?.invalidate()     // jos vapautus jää kuulematta (esim. salasanakenttä), luetaan näppäimen tila suoraan
        let lippu = valittu.cgLippu
        vahti = Timer.scheduledTimer(withTimeInterval: 0.25, repeats: true) { [weak self] _ in if !Testit.kaynnissa, !CGEventSource.flagsState(.combinedSessionState).contains(lippu) { self?.vapautus(Self.nyt) } }
    }
    private func vapautus(_ aika: TimeInterval) {
        guard let p = painettu else { return }
        // Macin omat pikanäppäimet (Command+Tab, Command+välilyönti) eivät näy tapahtumina, mutta näppäilylaskuri kasvaa.
        if aika - p < 2, Self.nappailyja &- laskuri > Liitos.liitoksia &- omat { keskeyta(); return }
        painettu = nil; vahti?.invalidate(); ylos?(aika - p)
    }
}
