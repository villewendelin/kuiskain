using System.Text.Json;

namespace Kuiskain.Ydin;

public sealed record Korvaus(string Vaarin, string Oikein) { public Guid Id { get; init; } = Guid.NewGuid(); }       // Macin versio vaatii tunnisteen

public sealed class SanastoTiedot
{
    public List<string> Sanat { get; set; } = [];
    public List<Korvaus> Korvaukset { get; set; } = [];
}

/// <summary>Sama tiedostomuoto kuin Macissa, joten sanaston voi siirtää koneelta toiselle.</summary>
public sealed class Sanasto
{
    public const int EnintaanSanoja = 100, EnintaanMerkkeja = 1000;      // suoratoistomallin rajat
    static readonly JsonSerializerOptions muoto = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public SanastoTiedot T { get; }
    public event Action? Muuttui;

    public Sanasto()
    {
        T = new();
        if (!File.Exists(Polut.Sanasto)) return;
        try { T = JsonSerializer.Deserialize<SanastoTiedot>(File.ReadAllBytes(Polut.Sanasto), muoto) ?? new(); }
        catch (Exception e)
        {
            Loki.Kirjaa("sanasto ei aukea, vanha tiedosto jää talteen: " + e.GetType().Name);
            try { File.Copy(Polut.Sanasto, Polut.Sanasto + ".rikki", true); } catch (IOException) { }
        }
    }
    void Tallenna()
    {
        try { Polut.Kirjoita(Polut.Sanasto, JsonSerializer.SerializeToUtf8Bytes(T, muoto)); } catch (IOException e) { Loki.Kirjaa("sanaston tallennus: " + e.Message); }
        Muuttui?.Invoke();
    }

    /// <summary>Listan alusta niin monta sanaa kuin malli ottaa.</summary>
    public List<string> Mallille()
    {
        var ulos = new List<string>(); var n = 0;
        foreach (var s in T.Sanat) if (ulos.Count < EnintaanSanoja && n + s.Length <= EnintaanMerkkeja) { ulos.Add(s); n += s.Length; }
        return ulos;
    }
    public void Lisaa(string sana)
    {
        var s = sana.Trim();
        if (s.Length is 0 or > 50 || s.IndexOfAny(['<', '>', '{', '}', '[', ']', '\\']) >= 0) return;
        T.Sanat.RemoveAll(x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase));
        T.Sanat.Insert(0, s); Tallenna();
    }
    public void Lisaa(string vaarin, string oikein)
    {
        var v = vaarin.Trim(); var o = oikein.Trim();
        if (v.Length == 0 || o.Length == 0 || v == o) return;
        T.Korvaukset.RemoveAll(x => string.Equals(x.Vaarin, v, StringComparison.OrdinalIgnoreCase));
        T.Korvaukset.Insert(0, new(v, o)); Tallenna();
    }
    public void Poista(string sana) { T.Sanat.Remove(sana); Tallenna(); }
    public void Poista(Korvaus k) { T.Korvaukset.Remove(k); Tallenna(); }
}
