using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kuiskain.Ydin;

[Flags] public enum Muunnin { Ei = 0, Ctrl = 1, Alt = 2, Shift = 4, Win = 8 }

/// <summary>Pikanäppäin: muuntimet ja yksi näppäin (Windowsin virtuaalinäppäinkoodi).</summary>
public sealed record Yhdistelma(Muunnin Muuntimet, int Nappain)
{
    public override string ToString()
    {
        var o = new List<string>();
        if (Muuntimet.HasFlag(Muunnin.Ctrl)) o.Add("Ctrl");
        if (Muuntimet.HasFlag(Muunnin.Alt)) o.Add("Alt");
        if (Muuntimet.HasFlag(Muunnin.Shift)) o.Add("Shift");
        if (Muuntimet.HasFlag(Muunnin.Win)) o.Add("Win");
        o.Add(Nappaimet.Nimi(Nappain));
        return string.Join(" + ", o);
    }
}

public sealed class AsetusTiedot
{
    public string Kayttoliittyma { get; set; } = "auto";
    public string Kieli { get; set; } = Kielet.Oletus();
    public string Tapa { get; set; } = "pilvi";
    public int Pitonappain { get; set; } = Nappaimet.OikeaCtrl;        // 0 = ei pitonäppäintä
    public bool NopeaPainallus { get; set; } = true;
    public Yhdistelma? Pikanappain { get; set; } = new(Muunnin.Ctrl | Muunnin.Alt, Nappaimet.Valilyonti);
    public bool LahetaEnterilla { get; set; }
    public bool ValilyontiPeraan { get; set; } = true;
    public string? Mikrofoni { get; set; }
    public bool Aanimerkit { get; set; } = true;
    public bool SiistiTaytesanat { get; set; } = true;
    public bool NumerotNumeroina { get; set; } = true;
    public bool PikkuikkunaAina { get; set; } = true;
    public int AanetPaivia { get; set; } = 30;
    public bool Paivitykset { get; set; } = true;
    public double? IkkunaX { get; set; }
    public double? IkkunaY { get; set; }
    public bool Kayttoonotettu { get; set; }

    [JsonIgnore] public bool OnSuomi => Kieli == "fi";
    [JsonIgnore] public bool OnPilvi => Tapa != "paikallinen";
}

public sealed class Asetukset
{
    static readonly JsonSerializerOptions muoto = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    public AsetusTiedot T { get; private set; }
    public event Action? Muuttui;

    public Asetukset()
    {
        T = new();
        if (!File.Exists(Polut.Asetukset)) return;
        try { T = JsonSerializer.Deserialize<AsetusTiedot>(File.ReadAllBytes(Polut.Asetukset), muoto) ?? new(); }      // puuttuva kenttä saa oletuksen
        catch (Exception e) { Loki.Kirjaa("asetukset eivät aukea, käytetään oletuksia: " + e.GetType().Name); }
    }
    public void Muuta(Action<AsetusTiedot> m)
    {
        m(T);
        try { Polut.Kirjoita(Polut.Asetukset, JsonSerializer.SerializeToUtf8Bytes(T, muoto)); }
        catch (IOException e) { Loki.Kirjaa("asetusten tallennus: " + e.Message); }
        Muuttui?.Invoke();
    }
}

public static class Kielet
{
    /// <summary>Puheen kielet omalla nimellään. Tunnus menee sekä pilveen että oman koneen mallille.</summary>
    public static readonly (string Tunnus, string Nimi)[] Kaikki =
    [
        ("fi", "suomi"), ("sv", "svenska"), ("en", "English"), ("no", "norsk"), ("da", "dansk"), ("is", "íslenska"), ("et", "eesti"),
        ("lv", "latviešu"), ("lt", "lietuvių"), ("de", "Deutsch"), ("nl", "Nederlands"), ("fr", "français"), ("es", "español"), ("pt", "português"),
        ("it", "italiano"), ("pl", "polski"), ("cs", "čeština"), ("hu", "magyar"), ("ro", "română"), ("el", "ελληνικά"), ("tr", "Türkçe"),
        ("uk", "українська"), ("ru", "русский"), ("ar", "العربية"), ("hi", "हिन्दी"), ("vi", "Tiếng Việt"), ("ja", "日本語"), ("ko", "한국어"), ("zh", "中文")
    ];
    public static string Oletus() { string? alue = null; try { alue = RegionInfo.CurrentRegion.TwoLetterISORegionName; } catch (ArgumentException) { } return Oletus(CultureInfo.CurrentUICulture, alue); }
    /// <summary>Moni suomalainen käyttää konetta englanniksi mutta puhuu suomea, joten alue Suomi ratkaisee ensin.</summary>
    public static string Oletus(CultureInfo c, string? alue = null)
    {
        if (alue == "FI" && c.TwoLetterISOLanguageName != "sv") return "fi";
        var k = c.TwoLetterISOLanguageName is "nb" or "nn" ? "no" : c.TwoLetterISOLanguageName;
        return Kaikki.Any(x => x.Tunnus == k) ? k : "auto";
    }
}

/// <summary>Windows tallentaa avaimen DPAPI:lla. Testeissä säilö on muistissa.</summary>
public interface IAvainsailo { string? Lue(); bool Tallenna(string avain); void Poista(); }

public static class AvainMuoto
{
    public static string? Siisti(string s) { s = s.Trim(); return s.Length is >= 20 and <= 200 && s.All(c => c is > ' ' and < (char)127) ? s : null; }
}
