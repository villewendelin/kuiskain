import Foundation

/// Käyttöliittymän tekstit suomeksi ja englanniksi samassa kohdassa: T("suomeksi", "in English").
enum Kayttokieli {
    static var suomi: Bool {
        switch Asetukset.yhteinen.t.kayttoliittyma { case "fi": return true; case "en": return false; default: return jarjestelma == "fi" }
    }
    static var jarjestelma: String { String((Locale.preferredLanguages.first ?? "en").prefix(2)).lowercased() }
    static var alue: Locale { Locale(identifier: suomi ? "fi_FI" : "en_GB") }
}
func T(_ fi: String, _ en: String) -> String { Kayttokieli.suomi ? fi : en }

/// Puheen kielet. "auto" = malli tunnistaa kielen itse.
enum Puhekieli {
    static let koodit = ["fi", "en", "sv", "no", "da", "et", "de", "nl", "fr", "es", "it", "pt", "pl", "uk", "ru", "tr", "ar", "ja"]
    /// Moni suomalainen käyttää konetta englanniksi mutta puhuu suomea, joten alue Suomi ratkaisee ensin.
    static var oletus: String {
        let j = Kayttokieli.jarjestelma == "nb" ? "no" : Kayttokieli.jarjestelma
        if Locale.current.region?.identifier == "FI", j != "sv" { return "fi" }
        return koodit.contains(j) ? j : "auto"
    }
    static func nimi(_ k: String) -> String {
        if k == "auto" { return T("Tunnista itse", "Detect automatically") }
        let n = Kayttokieli.alue.localizedString(forLanguageCode: k) ?? k
        return n.prefix(1).uppercased() + n.dropFirst()
    }
}
