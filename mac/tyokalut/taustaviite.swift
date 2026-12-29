import Foundation
// taustaviite <taustakuva> <viite> <raaka levykuva>
// Kirjoittaa viittauksen taustakuvaan macOS:n omassa muodossa. dmgbuildin tekemää viittausta uusi Finder ei tunnista, ja tausta jää valkoiseksi.
// macOS lisää viittaukseen myös rakentajan levyn tunnisteen ja kansiopolun. Ne korvataan yhtä pitkillä täytteillä, koska tiedosto on julkinen.
let a = CommandLine.arguments
var d = try URL(fileURLWithPath: a[1]).bookmarkData(options: [.withoutImplicitSecurityScope], includingResourceValuesForKeys: nil, relativeTo: nil)
func peita(_ s: String) {
    let t = Data(s.utf8), x = Data(repeating: UInt8(ascii: "0"), count: t.count)
    while let r = d.range(of: t) { d.replaceSubrange(r, with: x) }
}
if let u = try URL(fileURLWithPath: "/").resourceValues(forKeys: [.volumeUUIDStringKey]).volumeUUIDString { peita(u) }
for o in URL(fileURLWithPath: a[3]).resolvingSymlinksInPath().pathComponents where o.count > 3 { peita(o) }
try d.write(to: URL(fileURLWithPath: a[2]))
