import SwiftUI
import AVFoundation
import ServiceManagement

enum Sivu: String, CaseIterable {
    case sanelut, sanasto, asetukset
    var nimi: String { switch self { case .sanelut: T("Sanelut", "Dictations"); case .sanasto: T("Sanasto", "Vocabulary"); case .asetukset: T("Asetukset", "Settings") } }
}
final class Ikkunatila: ObservableObject { @Published var sivu: Sivu = .sanelut; var kokeilu = false }

struct PaaNakyma: View {
    @ObservedObject var i: Ikkunatila
    @ObservedObject var a = Asetukset.yhteinen
    @ObservedObject var l = Luvat.yhteinen
    var body: some View {
        if !a.t.kayttoonotettu || !l.kaikki { Kayttoonotto() }
        else {
            VStack(spacing: 0) {
                Picker("", selection: $i.sivu) { ForEach(Sivu.allCases, id: \.self) { Text($0.nimi).tag($0) } }.pickerStyle(.segmented).labelsHidden().frame(width: 340).padding(.vertical, 12)
                Divider()
                switch i.sivu { case .sanelut: SanelutNakyma(); case .sanasto: SanastoNakyma(); case .asetukset: AsetusNakyma() }
            }.frame(minWidth: 660, minHeight: 500)
        }
    }
}

// MARK: käyttöönotto
final class Luvat: ObservableObject {
    static let yhteinen = Luvat()
    @Published var mikki = AVCaptureDevice.authorizationStatus(for: .audio) == .authorized
    @Published var liitto = Liitos.lupa
    var kaikki: Bool { mikki && liitto }
    var muuttui: (() -> Void)?
    private var ajastin: Timer?
    func seuraa() {
        ajastin = Timer.scheduledTimer(withTimeInterval: 1.5, repeats: true) { [weak self] _ in
            guard let s = self else { return }
            let m = AVCaptureDevice.authorizationStatus(for: .audio) == .authorized, l = Liitos.lupa
            if m != s.mikki || l != s.liitto { s.mikki = m; s.liitto = l; s.muuttui?() }
        }
    }
    func pyydaMikki() {
        if AVCaptureDevice.authorizationStatus(for: .audio) == .notDetermined { AVCaptureDevice.requestAccess(for: .audio) { _ in } }
        else { NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Microphone")!) }
    }
    func pyydaLiitto() {
        _ = AXIsProcessTrustedWithOptions(["AXTrustedCheckOptionPrompt": true] as CFDictionary)
        NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility")!)
    }
}

/// Kolme vaihetta: luvat, tunnistustapa ja kokeilu. Seuraavaan pääsee vasta, kun edellinen on kunnossa.
struct Kayttoonotto: View {
    @ObservedObject var l = Luvat.yhteinen
    @ObservedObject var a = Asetukset.yhteinen
    @ObservedObject var m = Lataus.yhteinen
    @State var vaihe = 1
    @State private var avainOk = Asetukset.avain() != nil
    @State private var teksti = ""
    @FocusState private var kentassa: Bool
    private var valmisVaihe: Bool { switch vaihe { case 1: l.kaikki; case 2: a.t.vainPaikallinen ? m.tila == .valmis : avainOk; default: true } }

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            HStack(spacing: 14) {
                Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 56, height: 56)
                VStack(alignment: .leading, spacing: 3) { Text(otsikko).font(.title.bold()); Text(selite).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
                Spacer()
                HStack(spacing: 6) { ForEach(1...3, id: \.self) { n in Capsule().fill(n <= vaihe ? Color.accentColor : Color.primary.opacity(0.15)).frame(width: n == vaihe ? 22 : 8, height: 8) } }
            }
            switch vaihe { case 1: luvat; case 2: ScrollView { TunnistusValinta(avainOk: $avainOk) }; default: kokeilu }
            Spacer(minLength: 0)
            HStack {
                if vaihe > 1 { Button(T("Takaisin", "Back")) { siirry(vaihe - 1) } }
                Spacer()
                Button(vaihe == 3 ? T("Valmis", "Done") : T("Jatka", "Continue")) { if vaihe == 3 { AppOhjain.yhteinen?.otaKayttoon() } else { siirry(vaihe + 1) } }
                    .buttonStyle(.borderedProminent).keyboardShortcut(vaihe == 3 ? nil : .defaultAction).disabled(!valmisVaihe).controlSize(.large).accessibilityIdentifier("jatka")
            }
        }.padding(28).frame(minWidth: 660, minHeight: 560, alignment: .topLeading)
    }
    private func siirry(_ n: Int) { vaihe = n; AppOhjain.yhteinen?.kokeilu(n == 3); if n == 3 { DispatchQueue.main.asyncAfter(deadline: .now() + 0.2) { kentassa = true } } }
    private var otsikko: String { switch vaihe { case 1: T("Tervetuloa Kuiskaimeen", "Welcome to Kuiskain"); case 2: T("Miten puhe muutetaan tekstiksi?", "How should speech become text?"); default: T("Kokeile", "Try it") } }
    private var selite: String { switch vaihe { case 1: T("Puhu, ja teksti ilmestyy kursorin kohtaan. Mac kysyy ensin kaksi lupaa.", "Speak, and the text appears at your cursor. Your Mac asks for two permissions first."); case 2: T("Voit vaihtaa tämän myöhemmin asetuksista.", "You can change this later in Settings."); default: Pitonappain.ohje } }

    private var luvat: some View {
        VStack(spacing: 12) {
            rivi(1, T("Mikrofoni", "Microphone"), T("Kuiskain kuuntelee vain, kun käynnistät sanelun.", "Kuiskain listens only while you dictate."), l.mikki) { Button(T("Salli mikrofoni", "Allow microphone")) { l.pyydaMikki() } }
            rivi(2, T("Tekstin kirjoittaminen puolestasi", "Typing text for you"), T("Avaa asetus ja laita listasta Kuiskain päälle. Lupaa tarvitaan näppäimen kuulemiseen ja tekstin liittämiseen.", "Open the setting and switch Kuiskain on in the list. It is needed to notice your key and to paste the text."), l.liitto) { Button(T("Avaa asetus", "Open setting")) { l.pyydaLiitto() } }
        }
    }
    private var kokeilu: some View {
        VStack(alignment: .leading, spacing: 14) {
            TextEditor(text: $teksti).font(.title3).scrollContentBackground(.hidden).scrollIndicators(.never).padding(10).frame(height: 150).background(RoundedRectangle(cornerRadius: 10).fill(Color.primary.opacity(0.05))).focused($kentassa)
                .overlay(alignment: .topLeading) { if teksti.isEmpty { Text(T("Teksti ilmestyy tähän.", "Your text appears here.")).font(.title3).foregroundStyle(.tertiary).padding(.horizontal, 15).padding(.vertical, 10).allowsHitTesting(false) } }
            Form { NappainValinnat(); KieliValinta() }.formStyle(.grouped).scrollDisabled(true).padding(.horizontal, -20)
            Label(T("Kuiskain käynnistyy jatkossa itsestään. Asetukset ja vanhat sanelut löydät yläpalkin mikrofonikuvakkeesta.", "Kuiskain starts by itself from now on. Find settings and past dictations under the microphone icon in the menu bar."), systemImage: "mic").font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
        }
    }
    private func rivi<B: View>(_ n: Int, _ o: String, _ s: String, _ ok: Bool, @ViewBuilder _ b: () -> B) -> some View {
        HStack(alignment: .center, spacing: 14) {
            Image(systemName: ok ? "checkmark.circle.fill" : "\(n).circle").font(.system(size: 26)).foregroundStyle(ok ? Color.green : Color.accentColor)
            VStack(alignment: .leading, spacing: 2) { Text(o).font(.headline); Text(s).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
            Spacer(minLength: 10)
            if !ok { b() }
        }.padding(14).background(RoundedRectangle(cornerRadius: 10).fill(Color.primary.opacity(0.05)))
    }
}

/// Pilvi omalla avaimella tai oma kone ilman avainta. Sama näkymä käyttöönotossa ja asetuksissa.
struct TunnistusValinta: View {
    @ObservedObject var a = Asetukset.yhteinen
    @ObservedObject var m = Lataus.yhteinen
    @Binding var avainOk: Bool
    @State private var avain = ""
    @State private var testaa = false
    @State private var viesti = ""
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            kortti("pilvi", "bolt.fill", T("Nopein ja tarkin", "Fastest and most accurate"), T("Teksti tulee lähes heti. Tarvitset oman ElevenLabs-avaimen, ja ääni ja sanasto lähtevät ElevenLabsiin.", "Text appears almost instantly. You need your own ElevenLabs key, and your audio and vocabulary are sent to ElevenLabs.")) {
                if avainOk { HStack { Label(T("Avain on tallessa", "Key saved"), systemImage: "checkmark.circle.fill").foregroundStyle(.green); Spacer(); Button(T("Poista avain", "Remove key")) { Asetukset.poistaAvain(); avainOk = false; viesti = "" } } }
                else {
                    VStack(alignment: .leading, spacing: 5) {
                        Text(T("1. Tee ilmainen tili ja avaa avainsivu.", "1. Create a free account and open the API keys page."))
                        Text(T("2. Paina Create API Key. Salli vain Speech to Text.", "2. Press Create API Key. Allow only Speech to Text."))
                        Text(T("3. Kopioi avain ja liitä se tähän.", "3. Copy the key and paste it here."))
                    }.font(.callout)
                    Button(T("Avaa avainsivu", "Open API keys page")) { NSWorkspace.shared.open(URL(string: "https://elevenlabs.io/app/settings/api-keys")!) }
                    HStack {
                        SecureField("", text: $avain, prompt: Text(T("Liitä avain", "Paste your key"))).textFieldStyle(.roundedBorder).labelsHidden().onSubmit(tallenna)
                        Button(T("Tallenna", "Save"), action: tallenna).disabled(avain.isEmpty || testaa); if testaa { ProgressView().controlSize(.small) }
                    }
                }
                if !viesti.isEmpty { Text(viesti).font(.callout).foregroundStyle(.orange) }
            }
            kortti("paikallinen", "lock.fill", T("Ilman avainta, omalla koneella", "No key, on this Mac"), T("Ilmainen, ja ääni ei lähde koneeltasi. Hieman hitaampi ja tekee enemmän virheitä. Lataus \(Lataus.koko).", "Free, and your audio never leaves this Mac. A little slower and less accurate. Download \(Lataus.koko).")) { MalliLataus() }
        }
    }
    private func tallenna() {
        let vanha = Asetukset.avain(); guard !testaa else { return }
        guard Asetukset.tallennaAvain(avain) else { viesti = T("Tämä ei näytä avaimelta. Kopioi se uudelleen.", "This does not look like a key. Copy it again."); return }
        testaa = true; viesti = ""
        Task { @MainActor in
            let v = await PilviYhteys.kokeile(); testaa = false
            if let v {
                if let vanha { _ = Asetukset.tallennaAvain(vanha) } else { Asetukset.poistaAvain() }
                viesti = v.localizedDescription + ". " + T("Tarkista, että avaimella on lupa Speech to Text.", "Check that the key has the Speech to Text permission.")
            } else { avainOk = true; avain = "" }
        }
    }
    private func kortti<S: View>(_ t: String, _ k: String, _ o: String, _ s: String, @ViewBuilder _ sisalto: () -> S) -> some View {
        let on = a.t.tapa == t
        return VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .top, spacing: 12) {
                Image(systemName: on ? "largecircle.fill.circle" : "circle").font(.title3).foregroundStyle(on ? Color.accentColor : .secondary)
                VStack(alignment: .leading, spacing: 3) { Label(o, systemImage: k).font(.headline); Text(s).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
                Spacer(minLength: 0)
            }.contentShape(Rectangle()).onTapGesture { a.t.tapa = t }.accessibilityElement(children: .combine).accessibilityAddTraits(on ? [.isButton, .isSelected] : .isButton).accessibilityAction { a.t.tapa = t }
            if on { VStack(alignment: .leading, spacing: 10, content: sisalto).padding(.leading, 30) }
        }.padding(14).background(RoundedRectangle(cornerRadius: 10).fill(Color.primary.opacity(0.05))).overlay(RoundedRectangle(cornerRadius: 10).strokeBorder(on ? Color.accentColor : .clear, lineWidth: 1.5))
    }
}
struct MalliLataus: View {
    @ObservedObject var m = Lataus.yhteinen
    var body: some View {
        switch m.tila {
        case .ei: Button(T("Lataa malli", "Download model") + " (\(Lataus.koko))") { m.aloita() }
        case .lataa(let o): HStack { ProgressView(value: o); Text(o.formatted(.percent.precision(.fractionLength(0)).locale(Kayttokieli.alue))).monospacedDigit().frame(width: 48, alignment: .trailing); Button(T("Keskeytä", "Pause")) { m.peru() } }
        case .tarkistaa: HStack { ProgressView().controlSize(.small); Text(T("Tarkistetaan…", "Checking…")) }
        case .valmis: HStack { Label(T("Malli on ladattu", "Model downloaded"), systemImage: "checkmark.circle.fill").foregroundStyle(.green); Spacer(); Button(T("Poista malli", "Remove model")) { m.poista() } }
        case .virhe(let s): HStack { Text(s).font(.callout).foregroundStyle(.orange); Spacer(); Button(T("Jatka latausta", "Continue download")) { m.aloita() } }
        }
    }
}

// MARK: sanelut
struct SanelutNakyma: View {
    @ObservedObject var h = Historia.yhteinen
    @State private var haku = ""
    @State private var korjattava: Merkinta?
    @State private var soitin: AVAudioPlayer?
    var rivit: [Merkinta] { let r = haku.isEmpty ? h.rivit : h.rivit.filter { $0.teksti.localizedCaseInsensitiveContains(haku) }; return Array(r.prefix(300)) }
    var body: some View {
        VStack(spacing: 0) {
            HStack { Image(systemName: "magnifyingglass").foregroundStyle(.secondary); TextField(T("Hae saneluista", "Search dictations"), text: $haku).textFieldStyle(.plain) }.padding(10)
            Divider()
            if rivit.isEmpty {
                VStack(spacing: 8) { Image(systemName: "mic").font(.system(size: 34)).foregroundStyle(.secondary); Text(haku.isEmpty ? Pitonappain.ohje : T("Ei osumia.", "No matches.")).foregroundStyle(.secondary) }.frame(maxWidth: .infinity, maxHeight: .infinity)
            } else { ScrollView { LazyVStack(alignment: .leading, spacing: 0) { ForEach(rivit) { m in rivi(m); Divider() } } } }
        }.sheet(item: $korjattava) { KorjausNakyma(m: $0) }
    }
    private func rivi(_ m: Merkinta) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(spacing: 8) {
                Text(m.aika.formatted(.dateTime.locale(Kayttokieli.alue).day().month(.defaultDigits).hour().minute())).foregroundStyle(.secondary)
                Text(PikkuNakyma.aika(m.kesto.rounded())).foregroundStyle(.secondary)
                if m.lahde == "paikallinen" { merkki(T("oma kone", "this Mac"), .orange) } else if m.lahde == "peruttu" { merkki(T("peruttu", "cancelled"), .gray) } else if m.lahde == "hiljainen" { merkki(T("ei puhetta", "no speech"), .gray) } else if m.lahde == "virhe" { merkki(T("ei onnistunut", "failed"), .red) }
                Spacer()
                if !m.teksti.isEmpty {
                    Button(T("Korjaa sana", "Correct a word")) { korjattava = m }
                    Button { NSPasteboard.general.clearContents(); NSPasteboard.general.setString(m.teksti, forType: .string) } label: { Image(systemName: "doc.on.doc") }.help(T("Kopioi teksti", "Copy text"))
                }
                if Historia.aani(m.id) != nil {
                    Button { if let u = Historia.aani(m.id), u.pathExtension == "m4a" { soitin = try? AVAudioPlayer(contentsOf: u); soitin?.play() } } label: { Image(systemName: "play.fill") }.help(T("Kuuntele", "Play"))
                    Button { Sanelija.yhteinen.tunnistaUudelleen(m) } label: { Image(systemName: "arrow.clockwise") }.help(T("Tunnista uudelleen", "Transcribe again"))
                }
                Button { Historia.yhteinen.poista(m.id) } label: { Image(systemName: "trash") }.help(T("Poista", "Delete"))
            }.font(.caption).buttonStyle(.borderless)
            Text(m.teksti.isEmpty ? (Historia.aani(m.id) == nil ? T("Ei tekstiä.", "No text.") : T("Ei tekstiä. Tunnista uudelleen nuolesta.", "No text. Use the arrow to transcribe again.")) : m.teksti).foregroundStyle(m.teksti.isEmpty ? .secondary : .primary).textSelection(.enabled).fixedSize(horizontal: false, vertical: true)
        }.padding(.horizontal, 16).padding(.vertical, 10).frame(maxWidth: .infinity, alignment: .leading)
    }
    private func merkki(_ s: String, _ c: Color) -> some View { Text(s).padding(.horizontal, 6).padding(.vertical, 1).background(Capsule().fill(c.opacity(0.2))).foregroundStyle(c) }
}

struct KorjausNakyma: View {
    let m: Merkinta
    @Environment(\.dismiss) private var sulje
    @State private var vaarin = ""
    @State private var oikein = ""
    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text(T("Korjaa sana", "Correct a word")).font(.title2.bold())
            Text(T("Napauta väärin mennyttä sanaa. Kuiskain kirjoittaa sen jatkossa oikein.", "Tap the wrong word. Kuiskain will write it correctly from now on.")).foregroundStyle(.secondary)
            ScrollView { Virta(sanat: m.teksti.split(separator: " ").map(String.init)) { s in let p = s.trimmingCharacters(in: .punctuationCharacters); vaarin = vaarin.isEmpty ? p : vaarin + " " + p } }.frame(height: 110)
            HStack { TextField(T("Väärin", "Wrong"), text: $vaarin); Image(systemName: "arrow.right"); TextField(T("Oikein", "Right"), text: $oikein) }.textFieldStyle(.roundedBorder)
            HStack { Button(T("Tyhjennä", "Clear")) { vaarin = ""; oikein = "" }; Spacer(); Button(T("Peru", "Cancel")) { sulje() }.keyboardShortcut(.cancelAction)
                Button(T("Tallenna", "Save")) {
                    Sanasto.yhteinen.lisaa(vaarin: vaarin, oikein: oikein); Sanasto.yhteinen.lisaa(sana: oikein)
                    var u = m; u.teksti = Siistija.korvaa(m.teksti, Sanasto.yhteinen.t.korvaukset); Historia.yhteinen.lisaa(u); sulje()
                }.keyboardShortcut(.defaultAction).disabled(vaarin.isEmpty || oikein.isEmpty) }
        }.padding(22).frame(width: 520)
    }
}
struct Virta: View {        // sanat riveille kiedottuina
    let sanat: [String]; let valinta: (String) -> Void
    var body: some View {
        VirtaAsettelu { ForEach(Array(sanat.enumerated()), id: \.offset) { _, s in Button(s) { valinta(s) }.buttonStyle(.bordered).controlSize(.small) } }.frame(maxWidth: .infinity, alignment: .leading)
    }
}
struct VirtaAsettelu: Layout {
    private func sijoita(_ l: CGFloat, _ s: Subviews) -> ([CGPoint], CGFloat) {
        var p: [CGPoint] = [], x: CGFloat = 0, y: CGFloat = 0, r: CGFloat = 0
        for v in s { let k = v.sizeThatFits(.unspecified); if x > 0, x + k.width > l { x = 0; y += r + 5; r = 0 }; p.append(CGPoint(x: x, y: y)); x += k.width + 5; r = max(r, k.height) }
        return (p, y + r)
    }
    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize { let l = proposal.width ?? 460; return CGSize(width: l, height: sijoita(l, subviews).1) }
    func placeSubviews(in b: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) { for (v, q) in zip(subviews, sijoita(b.width, subviews).0) { v.place(at: CGPoint(x: b.minX + q.x, y: b.minY + q.y), proposal: .unspecified) } }
}

// MARK: sanasto
struct SanastoNakyma: View {
    @ObservedObject var s = Sanasto.yhteinen
    @State private var uusi = ""
    @State private var vaarin = ""
    @State private var oikein = ""
    var body: some View {
        HStack(alignment: .top, spacing: 0) {
            VStack(alignment: .leading, spacing: 10) {
                Text(T("Nimet ja termit", "Names and terms")).font(.headline)
                Text(T("Lisää nimet ja sanat, joita käytät usein. Mukaan mahtuu \(Sanasto.enintaanSanoja), nyt \(s.mallille.count).", "Add names and words you use often. Up to \(Sanasto.enintaanSanoja), now \(s.mallille.count).")).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                HStack { TextField(T("Uusi sana", "New word"), text: $uusi).textFieldStyle(.roundedBorder).onSubmit(lisaa); Button(T("Lisää", "Add"), action: lisaa).disabled(uusi.isEmpty) }
                let k = Set(s.mallille)
                List { ForEach(s.t.sanat, id: \.self) { x in HStack { Text(x).foregroundStyle(k.contains(x) ? .primary : .secondary); Spacer(); poisto { s.t.sanat.removeAll { $0 == x } } } } }.listStyle(.bordered)
            }.padding(16).frame(width: 260)
            Divider()
            VStack(alignment: .leading, spacing: 10) {
                Text(T("Korvaukset", "Replacements")).font(.headline)
                Text(T("Aina väärin menevä sana vaihtuu oikeaksi. Taivutus säilyy: Git Hubista → GitHubista.", "A word that always comes out wrong is replaced with the right one.")).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                HStack { TextField(T("Väärin", "Wrong"), text: $vaarin); TextField(T("Oikein", "Right"), text: $oikein).onSubmit(lisaaK); Button(T("Lisää", "Add"), action: lisaaK).disabled(vaarin.isEmpty || oikein.isEmpty) }.textFieldStyle(.roundedBorder)
                List { ForEach(s.t.korvaukset) { x in HStack { Text(x.vaarin).foregroundStyle(.secondary); Image(systemName: "arrow.right").font(.caption).foregroundStyle(.secondary); Text(x.oikein); Spacer(); poisto { s.t.korvaukset.removeAll { $0.id == x.id } } } } }.listStyle(.bordered)
            }.padding(16)
        }
    }
    private func lisaa() { s.lisaa(sana: uusi); uusi = "" }
    private func lisaaK() { s.lisaa(vaarin: vaarin, oikein: oikein); vaarin = ""; oikein = "" }
    private func poisto(_ t: @escaping () -> Void) -> some View { Button(action: t) { Image(systemName: "minus.circle") }.buttonStyle(.borderless).foregroundStyle(.secondary).help(T("Poista", "Delete")) }
}

// MARK: asetukset
/// Pitonäppäin ja pikanäppäin. Uusi valinta toimii heti.
struct NappainValinnat: View {
    @ObservedObject var a = Asetukset.yhteinen
    var body: some View {
        Picker(T("Pidä pohjassa ja puhu", "Hold and speak"), selection: $a.t.pitonappain) { ForEach(Pitonappain.allCases, id: \.self) { Text($0.nimi).tag($0) } }
        if a.t.pitonappain == .fn { Text(T("Valitse Macin näppäimistöasetuksista kohtaan Kun painetaan 🌐-näppäintä (Press 🌐 key to) arvo Älä tee mitään (Do Nothing).", "In System Settings > Keyboard, set Press 🌐 key to Do Nothing, so fn does not open anything else.")).font(.callout).foregroundStyle(.secondary) }
        LabeledContent(T("Päälle ja pois", "Start and stop")) { PikanappainKentta() }
    }
}
struct PikanappainKentta: View {
    @ObservedObject var a = Asetukset.yhteinen
    @State private var kuuntelee = false
    @State private var tarkkailija: Any?
    @State private var viesti = ""
    var body: some View {
        VStack(alignment: .trailing, spacing: 4) {
            HStack(spacing: 6) {
                Button(kuuntelee ? T("Paina yhdistelmää…", "Press keys…") : a.t.pikanappain?.nimi ?? T("Valitse", "Choose")) { kuuntelee ? lopeta() : aloita() }.frame(minWidth: 130, alignment: .trailing).tint(kuuntelee ? .accentColor : nil)
                if a.t.pikanappain != nil, !kuuntelee { Button { a.t.pikanappain = nil; viesti = "" } label: { Image(systemName: "xmark.circle.fill") }.buttonStyle(.borderless).foregroundStyle(.secondary).help(T("Poista pikanäppäin", "Remove shortcut")).accessibilityLabel(T("Poista pikanäppäin", "Remove shortcut")) }
            }
            if !viesti.isEmpty { Text(viesti).font(.caption).foregroundStyle(.orange) }
        }.onDisappear { if kuuntelee { lopeta() } }
            .onReceive(NotificationCenter.default.publisher(for: NSWindow.didResignKeyNotification)) { _ in if kuuntelee { lopeta() } }       // muuten näppäimet jäisivät pois käytöstä
    }
    private func aloita() {
        kuuntelee = true; viesti = ""; Sanelija.yhteinen.nappaimet.paivitaValinnat(tallennus: true)
        tarkkailija = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { e in
            if e.keyCode == 53 { lopeta(); return nil }
            guard let p = Pikanappain(e) else { viesti = T("Valitse F-näppäin, ⌥ Space tai kaksi näppäimistä ⌃ ⌥ ⌘ ja kirjain.", "Use an F key, ⌥ Space, or two of ⌃ ⌥ ⌘ plus a letter."); return nil }
            a.t.pikanappain = p; lopeta()
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.1) { viesti = Sanelija.yhteinen.nappaimet.pikanappainVarattu ? T("Toinen ohjelma käyttää tätä. Valitse toinen.", "Another app uses this. Choose another.") : "" }
            return nil
        }
    }
    private func lopeta() { kuuntelee = false; if let t = tarkkailija { NSEvent.removeMonitor(t); tarkkailija = nil }; Sanelija.yhteinen.nappaimet.paivitaValinnat() }
}
struct KieliValinta: View {
    @ObservedObject var a = Asetukset.yhteinen
    var body: some View { Picker(T("Kieli, jota puhun", "Language I speak"), selection: $a.t.kieli) { Text(Puhekieli.nimi("auto")).tag("auto"); Divider(); ForEach(Puhekieli.koodit, id: \.self) { Text(Puhekieli.nimi($0)).tag($0) } } }
}

struct AsetusNakyma: View {
    @ObservedObject var a = Asetukset.yhteinen
    @ObservedObject var p = Paivitykset.yhteinen
    @State private var kirjautuessa = SMAppService.mainApp.status == .enabled
    @State private var mikit = Aani.mikrofonit()
    @State private var avainOk = Asetukset.avain() != nil
    @State private var varmistus = false
    var body: some View {
        Form {
            Section(T("Näppäimet", "Keys")) {
                NappainValinnat()
                Toggle(T("Nopea painallus jättää sanelun päälle", "A quick tap keeps dictation on"), isOn: $a.t.nopeaPainallus).disabled(a.t.pitonappain == .ei)
                LabeledContent(T("Peru sanelu", "Cancel dictation"), value: "Esc")
            }
            Section(T("Teksti", "Text")) {
                KieliValinta()
                Toggle(isOn: $a.t.lahetaEnterilla) { Text(T("Paina Enter tekstin jälkeen", "Press Enter after the text")); Text(T("Viesti lähtee heti, kun lopetat puhumisen.", "Your message is sent as soon as you stop speaking.")) }
                Toggle(T("Lisää välilyönti tekstin perään", "Add a space after the text"), isOn: $a.t.valilyontiPeraan).disabled(a.t.lahetaEnterilla)
                if a.t.kieli == "fi" {
                    Toggle(T("Poista täytesanat (öö, niinku) ja takeltelut", "Remove filler words and stutters"), isOn: $a.t.siistiTaytesanat)
                    Toggle(T("Kirjoita luvut numeroina (viiskyt yheksän → 59)", "Write numbers as digits"), isOn: $a.t.numerotNumeroina)
                }
            }
            Section(T("Puheen tunnistus", "Speech recognition")) {
                TunnistusValinta(avainOk: $avainOk).padding(.vertical, 4)
                if !a.t.vainPaikallinen {
                    VStack(alignment: .leading, spacing: 8) { Text(T("Varalle ilman nettiä", "Offline backup")); Text(T("Jos netti tai ElevenLabs ei vastaa, Kuiskain käyttää oman koneen mallia.", "If the internet or ElevenLabs does not answer, Kuiskain uses the model on this Mac.")).font(.callout).foregroundStyle(.secondary); MalliLataus() }
                }
            }
            Section(T("Ääni", "Sound")) {
                Picker(T("Mikrofoni", "Microphone"), selection: $a.t.mikrofoni) { Text(T("Macin oletus", "Mac default")).tag(String?.none); ForEach(mikit, id: \.uniqueID) { Text($0.localizedName).tag(String?.some($0.uniqueID)) } }
                Toggle(T("Merkkiäänet", "Sound effects"), isOn: $a.t.aanimerkit)
            }
            Section(T("Sovellus", "App")) {
                Picker(T("Sovelluksen kieli", "App language"), selection: $a.t.kayttoliittyma) { Text(T("Macin kieli", "Mac language")).tag("auto"); Text("Suomi").tag("fi"); Text("English").tag("en") }
                Toggle(T("Näytä pieni ikkuna aina", "Always show the small window"), isOn: $a.t.pikkuikkunaAina)
                Toggle(T("Käynnistä, kun kirjaudun Maciin", "Start when I log in"), isOn: $kirjautuessa).onChange(of: kirjautuessa) { _, k in do { if k { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() } } catch { loki("kirjautuessa: \(error)") } }
                Toggle(T("Kerro uudesta versiosta", "Tell me about new versions"), isOn: $a.t.paivitykset).onChange(of: a.t.paivitykset) { _, _ in p.tarkista() }
                LabeledContent(T("Versio", "Version") + " \(Paivitykset.versio)") { if let u = p.uusi { Button(T("Lataa versio \(u)", "Download version \(u)")) { p.avaa() } } else { Link("GitHub", destination: Paivitykset.sivu) } }
            }
            Section(T("Tietosi", "Your data")) {
                Picker(T("Säilytä äänitteet", "Keep recordings"), selection: $a.t.aanetPaivia) { Text(T("Vain epäonnistuneet", "Only failed ones")).tag(0); Text(T("7 päivää", "7 days")).tag(7); Text(T("30 päivää", "30 days")).tag(30); Text(T("90 päivää", "90 days")).tag(90) }.onChange(of: a.t.aanetPaivia) { _, _ in Historia.yhteinen.siivoa() }
                Text(T("Sanelut ja äänitteet tallentuvat vain tälle koneelle. Kun käytät ElevenLabs-avainta, ääni ja sanasto lähtevät ElevenLabsiin tunnistusta varten.", "Dictations and recordings are saved on this Mac only. With an ElevenLabs key, your audio and vocabulary are sent to ElevenLabs for recognition.")).font(.callout).foregroundStyle(.secondary)
                Button(T("Poista kaikki sanelut…", "Delete all dictations…"), role: .destructive) { varmistus = true }.confirmationDialog(T("Poistetaanko kaikki sanelut ja äänitteet?", "Delete all dictations and recordings?"), isPresented: $varmistus) { Button(T("Poista", "Delete"), role: .destructive) { Historia.yhteinen.tyhjenna() } } message: { Text(T("Tätä ei voi perua.", "This cannot be undone.")) }
            }
        }.formStyle(.grouped).onAppear { mikit = Aani.mikrofonit(); kirjautuessa = SMAppService.mainApp.status == .enabled }
    }
}
