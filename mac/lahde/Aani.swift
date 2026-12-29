import AVFoundation
import AppKit

/// Mikrofonin äänitys 16 kHz:n monona. Jokaisella sanelulla on oma olionsa, joten edellisen lopetus ei voi koskea seuraavaan.
final class Aani: NSObject, AVCaptureAudioDataOutputSampleBufferDelegate {
    private let jono = DispatchQueue(label: "sanelu.aani", qos: .userInteractive)
    private var istunto: AVCaptureSession?, hylatyt: [AVCaptureSession] = [], tarkkailija: NSObjectProtocol?
    private var saaja: ((Data) -> Void)?
    var alkoi: (() -> Void)?
    private var testiLoppu = false

    static func mikrofonit() -> [AVCaptureDevice] {
        AVCaptureDevice.DiscoverySession(deviceTypes: [.microphone, .external], mediaType: .audio, position: .unspecified).devices
    }
    static func valittu() -> AVCaptureDevice? {
        if let id = Asetukset.yhteinen.t.mikrofoni, let d = AVCaptureDevice(uniqueID: id), d.isConnected { return d }
        return AVCaptureDevice.default(for: .audio)
    }

    func aloita(alkoi: @escaping () -> Void, saaja: @escaping (Data) -> Void, virhe: @escaping (String) -> Void) {
        if let l = Testit.lahde { l(alkoi, saaja) { [weak self] in self?.testiLoppu ?? true }; return }
        jono.async { [self] in self.saaja = saaja; self.alkoi = alkoi; avaa(virhe) }
    }
    private func avaa(_ virhe: @escaping (String) -> Void) {
        guard let laite = Self.valittu(), let sisaan = try? AVCaptureDeviceInput(device: laite) else { virhe(T("Mikrofonia ei löydy", "No microphone found")); return }
        let s = AVCaptureSession(), ulos = AVCaptureAudioDataOutput()
        ulos.audioSettings = [AVFormatIDKey: kAudioFormatLinearPCM, AVSampleRateKey: 16000, AVNumberOfChannelsKey: 1, AVLinearPCMBitDepthKey: 16, AVLinearPCMIsFloatKey: false, AVLinearPCMIsBigEndianKey: false, AVLinearPCMIsNonInterleaved: false]
        guard s.canAddInput(sisaan), s.canAddOutput(ulos) else { virhe(T("Mikrofoni ei käynnisty", "The microphone does not start")); return }
        s.addInput(sisaan); s.addOutput(ulos); ulos.setSampleBufferDelegate(self, queue: jono)
        istunto = s
        // Mac voi hylätä käynnistyksen heti, vaikka isRunning on tosi. Ainoa merkki siitä on tämä ilmoitus.
        tarkkailija = NotificationCenter.default.addObserver(forName: AVCaptureSession.runtimeErrorNotification, object: s, queue: nil) { [weak self, weak s] n in
            let e = n.userInfo?[AVCaptureSessionErrorKey] as? NSError
            self?.jono.async { if let self, let s, self.istunto === s { self.hylattiin(s, e, virhe) } }
        }
        if Testit.hylkaykset > 0 { Testit.hylkaykset -= 1; NotificationCenter.default.post(name: AVCaptureSession.runtimeErrorNotification, object: s); return }
        s.startRunning()
        if !s.isRunning { virhe(T("Mikrofoni ei käynnisty", "The microphone does not start")) }
    }
    /// Uusi yritys heti. Hylätty istunto pidetään tallessa sanelun loppuun, ettei uusi saa samaa muistipaikkaa, johon Macin vanhat kuuntelijat jäivät.
    private func hylattiin(_ s: AVCaptureSession, _ e: NSError?, _ virhe: @escaping (String) -> Void) {
        lopetaTarkkailu(); hylatyt.append(s); istunto = nil
        let koodi = (e?.userInfo[NSUnderlyingErrorKey] as? NSError)?.code ?? e?.code ?? 0
        loki("mikrofoni hylättiin (\(koodi)), uusi yritys \(hylatyt.count)")
        guard hylatyt.count <= 5 else { return }       // Sanelijan 2,5 s:n vahti jatkaa tästä
        jono.asyncAfter(deadline: .now() + 0.05 * Double(hylatyt.count - 1)) { [self] in if saaja != nil, istunto == nil { avaa(virhe) } }
    }
    private func lopetaTarkkailu() { if let t = tarkkailija { NotificationCenter.default.removeObserver(t); tarkkailija = nil } }
    /// Kutsuu valmis-lohkoa vasta, kun viimeinenkin ääni on toimitettu.
    func lopeta(_ valmis: @escaping () -> Void) {
        jono.async { [self] in
            lopetaTarkkailu(); testiLoppu = true; let s = hylatyt + [istunto].compactMap { $0 }; istunto = nil; hylatyt = []; saaja = nil; alkoi = nil
            valmis()
            DispatchQueue.global(qos: .utility).async { s.forEach { $0.stopRunning() } }
        }
    }
    func captureOutput(_ o: AVCaptureOutput, didOutput b: CMSampleBuffer, from c: AVCaptureConnection) {
        guard let saaja, let bb = CMSampleBufferGetDataBuffer(b) else { return }
        let n = CMBlockBufferGetDataLength(bb); guard n > 0 else { return }
        var d = Data(count: n)
        let r = d.withUnsafeMutableBytes { CMBlockBufferCopyDataBytes(bb, atOffset: 0, dataLength: n, destination: $0.baseAddress!) }
        guard r == noErr else { return }
        if let a = alkoi { alkoi = nil; a() }
        saaja(d)
    }
}

enum Merkkiaani {
    private static let alku = NSSound(contentsOfFile: "/System/Library/Sounds/Tink.aiff", byReference: true)
    private static let loppu = NSSound(contentsOfFile: "/System/Library/Sounds/Pop.aiff", byReference: true)
    private static let virheAani = NSSound(contentsOfFile: "/System/Library/Sounds/Basso.aiff", byReference: true)
    private static func soita(_ s: NSSound?, _ v: Float) { guard Asetukset.yhteinen.t.aanimerkit, let s else { return }; s.stop(); s.volume = v; s.play() }
    static func aloita() { soita(alku, 0.35) }
    static func lopeta() { soita(loppu, 0.3) }
    static func virhe() { soita(virheAani, 0.4) }
}

/// Muuntaa valmiin sanelun pieneksi m4a-tiedostoksi (noin 14 Mt tunnissa) ja poistaa raakaäänen vasta, kun muunnos onnistui.
enum AaniTiedosto {
    static func pakkaa(raaka: URL, kohde: URL) -> Bool {
        guard let d = try? Data(contentsOf: raaka), d.count > 3200 else { return false }
        let muoto = AVAudioFormat(commonFormat: .pcmFormatInt16, sampleRate: 16000, channels: 1, interleaved: true)!
        let n = AVAudioFrameCount(d.count / 2)
        guard let p = AVAudioPCMBuffer(pcmFormat: muoto, frameCapacity: n) else { return false }
        p.frameLength = n
        let vali = kohde.deletingLastPathComponent().appendingPathComponent("kesken-" + kohde.lastPathComponent)
        try? FileManager.default.removeItem(at: vali)
        d.withUnsafeBytes { memcpy(p.int16ChannelData![0], $0.baseAddress!, Int(n) * 2) }
        do { try autoreleasepool {
            let f = try AVAudioFile(forWriting: vali, settings: [AVFormatIDKey: kAudioFormatMPEG4AAC, AVSampleRateKey: 16000, AVNumberOfChannelsKey: 1, AVEncoderBitRateKey: 32000], commonFormat: .pcmFormatInt16, interleaved: true)
            try f.write(from: p)
        } } catch { loki("pakkaus: \(error)"); try? FileManager.default.removeItem(at: vali); return false }
        guard let t = lue(vali), t.count > d.count * 9 / 10, (try? FileManager.default.moveItem(at: vali, to: kohde)) != nil else { loki("pakkaus: tarkistus ei mennyt läpi, raakaääni jää"); try? FileManager.default.removeItem(at: vali); return false }
        try? FileManager.default.removeItem(at: raaka)
        return true
    }
    static func lue(_ u: URL) -> Data? {
        if u.pathExtension == "pcm" { return try? Data(contentsOf: u) }
        guard let f = try? AVAudioFile(forReading: u, commonFormat: .pcmFormatInt16, interleaved: true), let k = AVAudioFormat(commonFormat: .pcmFormatInt16, sampleRate: 16000, channels: 1, interleaved: true),
              let p = AVAudioPCMBuffer(pcmFormat: f.processingFormat, frameCapacity: AVAudioFrameCount(f.length)), (try? f.read(into: p)) != nil else { return nil }
        if f.processingFormat.sampleRate == 16000 && f.processingFormat.channelCount == 1 { return Data(bytes: p.int16ChannelData![0], count: Int(p.frameLength) * 2) }
        guard let c = AVAudioConverter(from: f.processingFormat, to: k), let q = AVAudioPCMBuffer(pcmFormat: k, frameCapacity: AVAudioFrameCount(Double(p.frameLength) * 16000 / f.processingFormat.sampleRate) + 64) else { return nil }
        var annettu = false
        c.convert(to: q, error: nil) { _, s in if annettu { s.pointee = .endOfStream; return nil }; annettu = true; s.pointee = .haveData; return p }
        return Data(bytes: q.int16ChannelData![0], count: Int(q.frameLength) * 2)
    }
}
