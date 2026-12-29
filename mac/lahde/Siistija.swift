import Foundation

/// Tekstin siistiminen kiinteillä säännöillä: ei tekoälyä, joten mitään ei katoa eikä keksitä.
enum Siistija {
    private static var valmiit: [(NSRegularExpression, String)]?
    private static let lukko = NSLock()
    static func nollaa() { lukko.withLock { valmiit = nil } }

    private static func re(_ s: String, _ o: NSRegularExpression.Options = [.caseInsensitive]) -> NSRegularExpression { try! NSRegularExpression(pattern: s, options: o) }
    private static func vaihda(_ t: String, _ r: NSRegularExpression, _ m: String) -> String {
        r.stringByReplacingMatches(in: t, range: NSRange(t.startIndex..., in: t), withTemplate: m)
    }

    // Suomen sijapäätteet, jotka saavat seurata korvattavaa sanaa: "Git Hubista" -> "GitHubista", mutta "mattona" ei ole "Matt" + pääte.
    // Konsonanttiin päättyvä nimi tarvitsee sidevokaalin (Erik-iä), joten Erika ei ole Erik + a.
    private static let sijat = "(?:n|a|ä|lla|llä|lle|lta|ltä|ssa|ssä|sta|stä|ksi|na|nä|t|tta|ttä|en|an|än|in|iin|een|on|hin|l|lt|s|st|le)"
    private static func paate(_ sana: String) -> String {
        let vokaali = "aeiouyäö".contains(sana.lowercased().last ?? "a")
        return "((?:" + (vokaali ? "[-:]?\(sijat)" : "(?:-?[ie]|:)\(sijat)|i") + ")?(?:kin|kaan|kään|han|hän|ko|kö)?)(?![\\p{L}\\d])"
    }

    static func korvaa(_ t: String, _ k: [Korvaus]) -> String {
        let saannot = lukko.withLock { () -> [(NSRegularExpression, String)] in
            if let v = valmiit { return v }
            let v = k.sorted { $0.vaarin.count > $1.vaarin.count }.map { x in
                let osat = x.vaarin.split(whereSeparator: { $0 == " " }).map { NSRegularExpression.escapedPattern(for: String($0)) }.joined(separator: "[ -]?")
                return (re("(?<![\\p{L}\\d])" + osat + paate(x.vaarin)), NSRegularExpression.escapedTemplate(for: x.oikein) + "$1")
            }
            valmiit = v; return v
        }
        return saannot.reduce(t) { vaihda($0, $1.0, $1.1) }
    }

    private static let oo = re("(?<![\\p{L}-])(?:ö{2,}|ä{2,}h?|öh+|m{3,}|hmm+|ööm+)(?![\\p{L}-])[,…]*\\s*")
    // "niinku" on täytesana, paitsi vertailussa ("niinku sä sanoit", "niinku aina"): silloin se jätetään.
    private static let niinku = re("(?<!(?<!\\p{L})(?:se|sen|tee|teet|tehdään|toimii|näyttää|kuulostaa|tuntuu|ihan|just|tavalla|tavallaan just|sama|samanlainen|samanlaisen|niin))(?:^|\\s+)(?<!\\p{L})niin?kun?(?!\\p{L})(?:--?)?(?!\\s+(?-i:\\p{Lu}))(?!\\s+(?:mä|mää|sä|sää|se|me|te|ne|hän|he|minä|sinä|toi|tää|tuo|tämä|noi|nää|siinä|tässä|siellä|täällä|aina|ennen|ennenkin|viimeks|viimeksi|sillon|silloin|eilen|normaalisti|yleensä|muutkin|muissa|muuallakin|sanoin|sanoit|sovittiin|puhuttiin|oli|on|ois|olis|nyt)(?!\\p{L}))")
    private static let katko = re("(?<![\\p{L}-])(?!(?:\\p{L}+-,\\s+)+\\p{L}+-?\\s+(?:ja|tai|sekä|eikä|että|eli)\\s)\\p{L}{1,14}--?(?:,|\\.{3}|…)\\s+")            // "ohje-, niin" -> "niin"
    private static let katko2 = re("(?<![\\p{L}-])\\p{L}{1,14}--\\s*")
    private static let takeltelu = re("(?<![\\p{L}-])(?!(?:k-k|e-e|win-win|x-x))(\\p{L}{1,6})(?:-\\1)+(?=[\\p{L}]*)")        // "hän-hän" -> "hän", "Lens-Lens" -> "Lens"
    private static let uusinta = re("(?<!\\p{L})((?:\\p{L}+\\s+){1,3})\u{1}\\s*\\1")          // "kuinka pal-, kuinka paljon" -> "kuinka paljon"
    private static let vali = re("[ \\t]{2,}"), valiMerkki = re("\\s+([,.!?…])(?![\\p{L}\\d])"), pilkkuPiste = re(",\\s*([.!?])(?!\\.)"), tuplaPiste = re("([.!?])(?:\\s+[.,](?![\\p{L}\\d.]))+"), tuplaPilkku = re(",(?:\\s*,)+"), alku = re("^(?:[\\s,…]|\\.(?![\\p{L}\\d]))+")

    static func siisti(_ alkup: String) -> String {
        var t = alkup
        t = vaihda(t, oo, "")
        t = vaihda(t, niinku, "")
        t = vaihda(t, katko, "\u{1}"); t = vaihda(t, katko2, "\u{1}")
        t = vaihda(t, uusinta, "$1"); t = t.replacingOccurrences(of: "\u{1}", with: "")
        t = vaihda(t, takeltelu, "$1")
        t = vaihda(t, vali, " "); t = vaihda(t, pilkkuPiste, "$1"); t = vaihda(t, tuplaPiste, "$1"); t = vaihda(t, valiMerkki, "$1"); t = vaihda(t, tuplaPilkku, ","); t = vaihda(t, alku, "")
        return isotAlut(t.trimmingCharacters(in: .whitespaces), alkup)
    }

    /// Jos täytesana poistui virkkeen alusta, seuraava sana saa ison alkukirjaimen.
    private static func isotAlut(_ t: String, _ alkup: String) -> String {
        guard alkup.first(where: { $0.isLetter })?.isUppercase == true else { return t }
        var m = Array(t), virkkeenAlku = true
        for i in m.indices {
            if m[i].isLetter || m[i].isNumber { if virkkeenAlku, m[i].isLowercase, !oliNain(m, i, alkup) { m[i] = Character(m[i].uppercased()) }; virkkeenAlku = false }
            else if ".!?".contains(m[i]) { virkkeenAlku = i + 1 < m.count && m[i + 1] == " " && !(i > 0 && m[i - 1] == ".") && !(i > 0 && m[i - 1].isNumber) }
        }
        return String(m)
    }

    /// Malli kirjoitti kohdan itse pienellä ("esim. tätä"), joten siihen ei kosketa.
    private static func oliNain(_ m: [Character], _ i: Int, _ alkup: String) -> Bool {
        guard i > 0 else { return false }
        var a = i - 1, l = i
        while a > 0, !m[a].isLetter { a -= 1 }
        while a > 0, m[a - 1].isLetter { a -= 1 }
        while l < m.count, m[l].isLetter { l += 1 }
        return alkup.contains(String(m[a..<l]))
    }

    // MARK: numerot. Vain 11-99 (ja sataluvut niiden kanssa), koska "yks" ja "sata" ovat usein tavallisia sanoja.
    private static let ykk: [(String, Int)] = [("yks|yksi", 1), ("kaks|kaksi", 2), ("kolme|kolm|kol", 3), ("neljä|nelj|nel", 4), ("viis|viisi", 5), ("kuus|kuusi", 6), ("seittemän|seitsemän|seiska", 7), ("kaheksan|kahdeksan|kasi", 8), ("yheksän|yhdeksän|ysi", 9)]
    private static let yv = ykk.map { $0.0 }.joined(separator: "|")
    private static let lukuRe = re("(?<![\\p{L}\\d-])(?<!tuhat\\s)(?<!tuhatta\\s)(?:(?:(\(yv))\\s?sataa|(sata))\\s?)?(?:(\(yv))(toista)|(\(yv))\\s?(?:kymmentä|kyt|kyä|kyn)(?:\\s?(\(yv)))?)(?![\\p{L}-])")
    private static func arvo(_ s: String) -> Int { ykk.first { $0.0.split(separator: "|").contains { $0.lowercased() == s.lowercased() } }?.1 ?? 0 }

    static func numerot(_ t: String) -> String {
        let ns = t as NSString; var ulos = "", kohta = 0
        for m in lukuRe.matches(in: t, range: NSRange(location: 0, length: ns.length)) {
            func g(_ i: Int) -> String? { m.range(at: i).location == NSNotFound ? nil : ns.substring(with: m.range(at: i)) }
            var n = 0
            if let x = g(1) { n += 100 * arvo(x) } else if g(2) != nil { n += 100 }
            if let x = g(3) { n += 10 + arvo(x) } else if let x = g(5) { n += 10 * arvo(x) + (g(6).map(arvo) ?? 0) }
            guard n > 0 else { continue }
            ulos += ns.substring(with: NSRange(location: kohta, length: m.range.location - kohta)) + String(n)
            kohta = m.range.location + m.range.length
        }
        return ulos + ns.substring(from: kohta)
    }

    static func kaikki(_ raaka: String) -> String {
        let a = Asetukset.yhteinen.t, suomi = a.kieli == "fi"      // säännöt tuntevat vain suomen
        var t = raaka.trimmingCharacters(in: .whitespacesAndNewlines)
        if suomi, a.siistiTaytesanat { t = siisti(t) }
        if suomi, a.numerotNumeroina { t = numerot(t) }
        return korvaa(t, Sanasto.yhteinen.t.korvaukset)
    }
}
