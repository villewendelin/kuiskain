using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Kuiskain.Ydin;

/// <summary>Tekstin siistiminen kiinteillä säännöillä: ei tekoälyä, joten mitään ei katoa eikä keksitä.
/// Siirretty tiedostosta mac/lahde/Siistija.swift. Muuta aina molempia ja aja vastaavuustesti (Testit/vastaavuus.sh).</summary>
public static class Siistija
{
    static Regex Re(string s) => new(s, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Suomen sijapäätteet, jotka saavat seurata korvattavaa sanaa: "Git Hubista" -> "GitHubista", mutta "erikseen" ei ole "Erik" + pääte.
    // Konsonanttiin päättyvä nimi tarvitsee sidevokaalin (Erik-iä), joten Erika ei ole Erik + a.
    const string Sijat = "(?:n|a|ä|lla|llä|lle|lta|ltä|ssa|ssä|sta|stä|ksi|na|nä|t|tta|ttä|en|an|än|in|iin|een|on|hin|l|lt|s|st|le)";
    static string Paate(string sana)
    {
        var vokaali = "aeiouyäö".Contains(char.ToLowerInvariant(sana[^1]));
        return "((?:" + (vokaali ? $"[-:]?{Sijat}" : $"(?:-?[ie]|:){Sijat}|i") + ")?(?:kin|kaan|kään|han|hän|ko|kö)?)(?![\\p{L}\\d])";
    }

    public static string Korvaa(string t, IEnumerable<Korvaus> k)
    {
        foreach (var x in k.Where(x => x.Vaarin.Trim().Length > 0).OrderByDescending(x => new StringInfo(x.Vaarin).LengthInTextElements))
        {
            var osat = string.Join("[ -]?", x.Vaarin.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape));
            t = Re("(?<![\\p{L}\\d])" + osat + Paate(x.Vaarin)).Replace(t, x.Oikein.Replace("$", "$$") + "${1}");
        }
        return t;
    }

    static readonly Regex oo = Re("(?<![\\p{L}-])(?:ö{2,}|ä{2,}h?|öh+|m{3,}|hmm+|ööm+)(?![\\p{L}-])[,…]*\\s*");
    // "niinku" on täytesana, paitsi vertailussa ("niinku sä sanoit", "niinku aina"): silloin se jätetään.
    static readonly Regex niinku = Re("(?<!(?<!\\p{L})(?:se|sen|tee|teet|tehdään|toimii|näyttää|kuulostaa|tuntuu|ihan|just|tavalla|tavallaan just|sama|samanlainen|samanlaisen|niin))(?:^|\\s+)(?<!\\p{L})niin?kun?(?!\\p{L})(?:--?)?(?!\\s+(?-i:\\p{Lu}))(?!\\s+(?:mä|mää|sä|sää|se|me|te|ne|hän|he|minä|sinä|toi|tää|tuo|tämä|noi|nää|siinä|tässä|siellä|täällä|aina|ennen|ennenkin|viimeks|viimeksi|sillon|silloin|eilen|normaalisti|yleensä|muutkin|muissa|muuallakin|sanoin|sanoit|sovittiin|puhuttiin|oli|on|ois|olis|nyt)(?!\\p{L}))");
    static readonly Regex katko = Re("(?<![\\p{L}-])(?!(?:\\p{L}+-,\\s+)+\\p{L}+-?\\s+(?:ja|tai|sekä|eikä|että|eli)\\s)\\p{L}{1,14}--?(?:,|\\.{3}|…)\\s+");     // "ohje-, niin" -> "niin"
    static readonly Regex katko2 = Re("(?<![\\p{L}-])\\p{L}{1,14}--\\s*");
    static readonly Regex takeltelu = Re("(?<![\\p{L}-])(?!(?:k-k|e-e|win-win|x-x))(\\p{L}{1,6})(?:-\\1)+(?=[\\p{L}]*)");      // "hän-hän" -> "hän"
    static readonly Regex uusinta = Re("(?<!\\p{L})((?:\\p{L}+\\s+){1,3})\u0001\\s*\\1");       // "kuinka pal-, kuinka paljon" -> "kuinka paljon"
    static readonly Regex vali = Re("[ \\t]{2,}"), valiMerkki = Re("\\s+([,.!?…])(?![\\p{L}\\d])"), pilkkuPiste = Re(",\\s*([.!?])(?!\\.)"),
        tuplaPiste = Re("([.!?])(?:\\s+[.,](?![\\p{L}\\d.]))+"), tuplaPilkku = Re(",(?:\\s*,)+"), alku = Re("^(?:[\\s,…]|\\.(?![\\p{L}\\d]))+");

    public static string Siisti(string alkup)
    {
        var t = oo.Replace(alkup, "");
        t = niinku.Replace(t, "");
        t = katko.Replace(t, "\u0001"); t = katko2.Replace(t, "\u0001");
        t = uusinta.Replace(t, "$1").Replace("\u0001", "");
        t = takeltelu.Replace(t, "$1");
        t = vali.Replace(t, " "); t = pilkkuPiste.Replace(t, "$1"); t = tuplaPiste.Replace(t, "$1"); t = valiMerkki.Replace(t, "$1"); t = tuplaPilkku.Replace(t, ","); t = alku.Replace(t, "");
        return IsotAlut(TrimVali(t), alkup);
    }
    static string TrimVali(string t)
    {
        static bool V(char c) => c == '\t' || char.GetUnicodeCategory(c) == UnicodeCategory.SpaceSeparator;
        int a = 0, l = t.Length; while (a < l && V(t[a])) a++; while (l > a && V(t[l - 1])) l--;
        return t[a..l];
    }

    // Merkit ovat käyttäjän näkemiä merkkejä (Swiftin Character), eivät UTF-16-yksiköitä.
    static bool Kirjain(string m) => Rune.GetRuneAt(m, 0) is var r && (Rune.IsLetter(r) || Rune.GetUnicodeCategory(r) == UnicodeCategory.LetterNumber);
    static bool Numero(string m) => Rune.IsNumber(Rune.GetRuneAt(m, 0));
    static bool Pieni(string m) => m.ToLowerInvariant() == m && m.ToUpperInvariant() != m;
    static List<string> Merkit(string t) { var u = new List<string>(); var e = StringInfo.GetTextElementEnumerator(t); while (e.MoveNext()) u.Add(e.GetTextElement()); return u; }

    /// <summary>Jos täytesana poistui virkkeen alusta, seuraava sana saa ison alkukirjaimen.</summary>
    static string IsotAlut(string t, string alkup)
    {
        var eka = Merkit(alkup).FirstOrDefault(Kirjain);
        if (eka == null || eka.ToUpperInvariant() != eka || eka.ToLowerInvariant() == eka) return t;
        var m = Merkit(t); var virkkeenAlku = true;
        for (var i = 0; i < m.Count; i++)
        {
            if (Kirjain(m[i]) || Numero(m[i])) { if (virkkeenAlku && Pieni(m[i]) && !OliNain(m, i, alkup)) m[i] = m[i].ToUpperInvariant(); virkkeenAlku = false; }
            else if (m[i] is "." or "!" or "?") virkkeenAlku = i + 1 < m.Count && m[i + 1] == " " && !(i > 0 && m[i - 1] == ".") && !(i > 0 && Numero(m[i - 1]));
        }
        return string.Concat(m);
    }
    /// <summary>Malli kirjoitti kohdan itse pienellä ("esim. tätä"), joten siihen ei kosketa.</summary>
    static bool OliNain(List<string> m, int i, string alkup)
    {
        if (i <= 0) return false;
        int a = i - 1, l = i;
        while (a > 0 && !Kirjain(m[a])) a--;
        while (a > 0 && Kirjain(m[a - 1])) a--;
        while (l < m.Count && Kirjain(m[l])) l++;
        return alkup.Contains(string.Concat(m[a..l]), StringComparison.Ordinal);
    }

    // Numerot: vain 11-99 (ja sataluvut niiden kanssa), koska "yks" ja "sata" ovat usein tavallisia sanoja.
    static readonly (string Sanat, int Arvo)[] ykk = [("yks|yksi", 1), ("kaks|kaksi", 2), ("kolme|kolm|kol", 3), ("neljä|nelj|nel", 4), ("viis|viisi", 5), ("kuus|kuusi", 6), ("seittemän|seitsemän|seiska", 7), ("kaheksan|kahdeksan|kasi", 8), ("yheksän|yhdeksän|ysi", 9)];
    static readonly string yv = string.Join("|", ykk.Select(x => x.Sanat));
    static readonly Regex lukuRe = Re($"(?<![\\p{{L}}\\d-])(?<!tuhat\\s)(?<!tuhatta\\s)(?:(?:({yv})\\s?sataa|(sata))\\s?)?(?:({yv})(toista)|({yv})\\s?(?:kymmentä|kyt|kyä|kyn)(?:\\s?({yv}))?)(?![\\p{{L}}-])");
    static int Arvo(string s) => ykk.FirstOrDefault(x => x.Sanat.Split('|').Contains(s.ToLowerInvariant())).Arvo;

    public static string Numerot(string t) => lukuRe.Replace(t, m =>
    {
        var n = 0;
        if (m.Groups[1].Success) n += 100 * Arvo(m.Groups[1].Value); else if (m.Groups[2].Success) n += 100;
        if (m.Groups[3].Success) n += 10 + Arvo(m.Groups[3].Value);
        else if (m.Groups[5].Success) n += 10 * Arvo(m.Groups[5].Value) + (m.Groups[6].Success ? Arvo(m.Groups[6].Value) : 0);
        return n > 0 ? n.ToString(CultureInfo.InvariantCulture) : m.Value;
    });

    /// <summary>Täytesanat ja numerot koskevat vain suomea, korvaukset kaikkia kieliä.</summary>
    public static string Kaikki(string raaka, AsetusTiedot a, IEnumerable<Korvaus> k)
    {
        var t = raaka.Trim();
        if (a.OnSuomi && a.SiistiTaytesanat) t = Siisti(t);
        if (a.OnSuomi && a.NumerotNumeroina) t = Numerot(t);
        return Korvaa(t, k);
    }
}
