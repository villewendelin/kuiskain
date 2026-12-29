import Foundation
import CryptoKit
import AppKit

/// Oman koneen puhemallin lataus sovelluksen sisällä. Tiedosto otetaan käyttöön vasta, kun tarkistussumma täsmää.
final class Lataus: NSObject, ObservableObject, URLSessionDownloadDelegate {
    static let yhteinen = Lataus()
    enum Tila: Equatable { case ei, lataa(Double), tarkistaa, valmis, virhe(String) }
    @Published private(set) var tila: Tila = Paikallinen.yhteinen.onko ? .valmis : .ei
    private var istunto: URLSession?, tehtava: URLSessionDownloadTask?, jatko: Data?

    /// Vähintään 16 Gt muistia: tarkin malli. Muuten kevyempi.
    static let iso = ProcessInfo.processInfo.physicalMemory >= 16 << 30
    static let malli = iso ? (nimi: "ggml-large-v3-q5_0.bin", summa: "d75795ecff3f83b5faa89d1900604ad8c780abd5739fae406de19f23ecd98ad1", gt: 1.1)
                           : (nimi: "ggml-large-v3-turbo-q5_0.bin", summa: "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2", gt: 0.6)
    static var osoite = ProcessInfo.processInfo.environment["KUISKAIN_MALLI"] ?? "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/"
    static var koko: String { malli.gt.formatted(.number.precision(.fractionLength(1)).locale(Kayttokieli.alue)) + T(" Gt", " GB") }

    func aloita() {
        if case .lataa = tila { return }; if tila == .tarkistaa { return }
        let i = URLSession(configuration: .default, delegate: self, delegateQueue: nil); istunto = i
        tehtava = jatko.map(i.downloadTask(withResumeData:)) ?? i.downloadTask(with: URL(string: Self.osoite + Self.malli.nimi)!)
        jatko = nil; aseta(.lataa(0)); tehtava?.resume()
    }
    func peru() { tehtava?.cancel { [weak self] d in self?.jatko = d }; aseta(Paikallinen.yhteinen.onko ? .valmis : .ei) }
    func poista() { Paikallinen.yhteinen.vapauta(); try? FileManager.default.removeItem(at: Polut.malli); aseta(.ei) }
    private func aseta(_ t: Tila) { DispatchQueue.main.async { self.tila = t } }

    func urlSession(_ s: URLSession, downloadTask: URLSessionDownloadTask, didWriteData: Int64, totalBytesWritten n: Int64, totalBytesExpectedToWrite k: Int64) {
        let o = k > 0 ? Double(n) / Double(k) : 0
        DispatchQueue.main.async { if case .lataa(let v) = self.tila, o - v >= 0.005 || o == 1 { self.tila = .lataa(o) } }
    }
    func urlSession(_ s: URLSession, downloadTask d: URLSessionDownloadTask, didFinishDownloadingTo u: URL) {
        aseta(.tarkistaa)
        guard (d.response as? HTTPURLResponse).map({ $0.statusCode < 300 }) ?? true, Self.summa(u) == Self.malli.summa else { loki("malli: tarkistussumma ei täsmää"); aseta(.virhe(T("Lataus ei onnistunut. Yritä uudelleen.", "Download failed. Try again."))); return }
        do {
            Paikallinen.yhteinen.vapauta(); try? FileManager.default.removeItem(at: Polut.malli)
            try FileManager.default.moveItem(at: u, to: Polut.malli); loki("malli ladattu: \(Self.malli.nimi)"); aseta(.valmis)
        } catch { loki("malli: \(error.localizedDescription)"); aseta(.virhe(error.localizedDescription)) }
    }
    func urlSession(_ s: URLSession, task: URLSessionTask, didCompleteWithError e: Error?) {
        s.finishTasksAndInvalidate()
        guard let e = e as NSError?, e.code != NSURLErrorCancelled else { return }
        jatko = e.userInfo[NSURLSessionDownloadTaskResumeData] as? Data
        aseta(.virhe(T("Lataus katkesi. Jatka painamalla uudelleen.", "Download interrupted. Press again to continue.")))
    }
    static func summa(_ u: URL) -> String? {
        guard let f = try? FileHandle(forReadingFrom: u) else { return nil }; defer { try? f.close() }
        var h = SHA256()
        while let d = autoreleasepool(invoking: { try? f.read(upToCount: 8 << 20) }), !d.isEmpty { h.update(data: d) }
        return h.finalize().map { String(format: "%02x", $0) }.joined()
    }
}

/// Kertoo uudesta versiosta. Ei asenna mitään itse eikä lähetä mitään tietoja.
final class Paivitykset: ObservableObject {
    static let yhteinen = Paivitykset()
    static let repo = "villewendelin/kuiskain"
    static let sivu = URL(string: "https://github.com/\(repo)")!
    static var versio: String { Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "0" }
    @Published private(set) var uusi: String?
    private var ajastin: Timer?

    func seuraa() {
        tarkista()
        ajastin = Timer.scheduledTimer(withTimeInterval: 86400, repeats: true) { [weak self] _ in self?.tarkista() }
    }
    func tarkista() {
        guard Asetukset.yhteinen.t.paivitykset else { uusi = nil; return }
        var r = URLRequest(url: URL(string: "https://api.github.com/repos/\(Self.repo)/releases/latest")!); r.setValue("Kuiskain", forHTTPHeaderField: "User-Agent"); r.timeoutInterval = 15
        URLSession.shared.dataTask(with: r) { d, _, _ in
            guard let d, let j = try? JSONSerialization.jsonObject(with: d) as? [String: Any], let t = j["tag_name"] as? String else { return }
            let v = t.trimmingCharacters(in: CharacterSet(charactersIn: "vV")), on = v.compare(Self.versio, options: .numeric) == .orderedDescending
            DispatchQueue.main.async { self.uusi = on ? v : nil }
        }.resume()
    }
    func avaa() { NSWorkspace.shared.open(Self.sivu.appendingPathComponent("releases/latest")) }
}
