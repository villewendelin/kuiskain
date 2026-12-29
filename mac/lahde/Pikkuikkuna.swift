import SwiftUI
import AppKit

struct PikkuNakyma: View {
    @ObservedObject var s = Sanelija.yhteinen
    @State private var paalla = false
    var siirra: (CGSize, Bool) -> Void = { _, _ in }

    var body: some View {
        sisalto
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .background(Capsule().fill(Color.black.opacity(s.tila == .valmis && !paalla ? 0.45 : 0.86)))
            .overlay(Capsule().strokeBorder(Color.white.opacity(0.16), lineWidth: 1))
            .contentShape(Capsule())
            .onHover { paalla = $0 }
            .onTapGesture { if s.tila == .valmis { s.vaihda() } }
            .gesture(DragGesture(minimumDistance: 4, coordinateSpace: .global).onChanged { siirra($0.translation, false) }.onEnded { siirra($0.translation, true) })
            .environment(\.colorScheme, .dark)
            .help("Kuiskain: " + Pitonappain.ohje)
    }
    @ViewBuilder private var sisalto: some View {
        switch s.tila {
        case .valmis:
            Image(systemName: "mic.fill").font(.system(size: 9)).foregroundStyle(.white.opacity(paalla ? 1 : 0.7))
        case .aanittaa:
            HStack(spacing: 9) {
                Circle().fill(s.varalla ? Color.orange : Color.red).frame(width: 9, height: 9)
                HStack(spacing: 2) { ForEach(s.tasot.indices, id: \.self) { i in Capsule().fill(.white.opacity(0.92)).frame(width: 2.5, height: max(3, min(24, CGFloat(s.tasot[i]).squareRoot() * 62))) } }.frame(height: 24).animation(.linear(duration: 0.08), value: s.tasot)
                TimelineView(.periodic(from: s.alku, by: 1)) { k in Text(Self.aika(k.date.timeIntervalSince(s.alku))).font(.system(size: 12, weight: .medium).monospacedDigit()).foregroundStyle(.white.opacity(0.85)) }
                if s.kasivapaa {
                    Button { s.peru() } label: { Image(systemName: "xmark.circle.fill") }.buttonStyle(.plain).foregroundStyle(.white.opacity(0.65)).help(T("Peru (Esc)", "Cancel (Esc)"))
                    Button { s.lopeta() } label: { Image(systemName: "checkmark.circle.fill") }.buttonStyle(.plain).foregroundStyle(.green).help(T("Valmis", "Done"))
                }
            }.font(.system(size: 17)).padding(.horizontal, 14)
        case .kasittelee:
            ProgressView().controlSize(.small)
        case .viesti(let t, let ok):
            HStack(spacing: 7) { Image(systemName: ok ? "checkmark.circle.fill" : "exclamationmark.triangle.fill").foregroundStyle(ok ? .green : .orange); Text(t).foregroundStyle(.white).lineLimit(1) }.font(.system(size: 12, weight: .medium)).padding(.horizontal, 12)
        }
    }
    static func aika(_ s: Double) -> String { let n = max(0, Int(s)); return String(format: "%d:%02d", n / 60, n % 60) }
    static func koko(_ t: Sanelija.Tila, kasivapaa: Bool) -> CGSize {
        switch t {
        case .valmis: return CGSize(width: 46, height: 20)
        case .aanittaa: return CGSize(width: kasivapaa ? 256 : 206, height: 38)
        case .kasittelee: return CGSize(width: 62, height: 38)
        case .viesti(let s, _): return CGSize(width: CGFloat(58 + s.count * 7), height: 34)
        }
    }
}

private final class PikkuHosting<V: View>: NSHostingView<V> { override func acceptsFirstMouse(for e: NSEvent?) -> Bool { true } }

final class Pikkuikkuna {
    private let paneeli: NSPanel
    private var tilaus: Any?, keski = CGPoint.zero, siirtoAlku: CGPoint?
    init() {
        paneeli = NSPanel(contentRect: NSRect(x: 0, y: 0, width: 46, height: 20), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        paneeli.level = .statusBar; paneeli.isOpaque = false; paneeli.backgroundColor = .clear; paneeli.hasShadow = false; paneeli.hidesOnDeactivate = false
        paneeli.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]; paneeli.becomesKeyOnlyIfNeeded = true
        paneeli.contentView = PikkuHosting(rootView: PikkuNakyma(siirra: { [weak self] _, loppu in self?.siirra(loppu) }))
        haeKeski()
        tilaus = Sanelija.yhteinen.objectWillChange.sink { [weak self] in DispatchQueue.main.async { self?.paivita() } }
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { [weak self] _ in self?.haeKeski(); self?.paivita() }
        paivita()
    }
    private func haeKeski() {
        let a = Asetukset.yhteinen.t
        if let x = a.ikkunaX, let y = a.ikkunaY, NSScreen.screens.contains(where: { $0.frame.insetBy(dx: 10, dy: 5).contains(CGPoint(x: x, y: y)) }) { keski = CGPoint(x: x, y: y) }
        else if let n = NSScreen.main { keski = CGPoint(x: n.visibleFrame.midX, y: n.visibleFrame.minY + 30) }
    }
    private func siirra(_ loppu: Bool) {       // hiiren todellinen paikka, koska ikkuna itse liikkuu
        let h = NSEvent.mouseLocation
        if siirtoAlku == nil { siirtoAlku = CGPoint(x: keski.x - h.x, y: keski.y - h.y) }
        keski = CGPoint(x: h.x + siirtoAlku!.x, y: h.y + siirtoAlku!.y); paivita()
        if loppu { siirtoAlku = nil; Asetukset.yhteinen.t.ikkunaX = keski.x; Asetukset.yhteinen.t.ikkunaY = keski.y }
    }
    func paivita() {
        let s = Sanelija.yhteinen, k = PikkuNakyma.koko(s.tila, kasivapaa: s.kasivapaa)
        var f = NSRect(x: keski.x - k.width / 2, y: keski.y - k.height / 2, width: k.width, height: k.height)
        if let n = NSScreen.screens.first(where: { $0.frame.contains(keski) })?.visibleFrame { f.origin.x = min(max(f.origin.x, n.minX + 4), n.maxX - k.width - 4) }
        if paneeli.frame != f { paneeli.setFrame(f, display: true) }
        let nakyy = s.tila != .valmis || (Asetukset.yhteinen.t.pikkuikkunaAina && s.kaytossa)
        if nakyy != paneeli.isVisible { if nakyy { paneeli.orderFrontRegardless() } else { paneeli.orderOut(nil) } }
    }
}
