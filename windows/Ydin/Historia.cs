using System.Text.Json;

namespace Kuiskain.Ydin;

/// <summary>Lahde: pilvi | paikallinen | peruttu | hiljainen | virhe</summary>
public sealed record Merkinta(string Id, DateTimeOffset Aika, double Kesto, string Teksti, string Raaka, string Lahde, double Odotus);

/// <summary>Jokainen sanelu tallennetaan rivinä tiedostoon. Sama tunniste uudelleen = uudempi rivi voittaa.</summary>
public sealed class Historia
{
    static readonly JsonSerializerOptions muoto = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    readonly Lock lukko = new(); readonly List<Merkinta> rivit = [];
    public event Action? Muuttui;
    public List<Merkinta> Rivit { get { lock (lukko) return [.. rivit]; } }
    public Merkinta? Uusin => Rivit.FirstOrDefault(r => r.Teksti.Length > 0);

    public Historia()
    {
        if (!File.Exists(Polut.Historia)) return;
        var h = new Dictionary<string, Merkinta>();
        try
        {
            foreach (var r in File.ReadLines(Polut.Historia))
                try { if (r.Length > 2 && JsonSerializer.Deserialize<Merkinta>(r, muoto) is { Id: not null } m) h[m.Id] = m; } catch (JsonException) { /* katkennut rivi ohitetaan */ }
        }
        catch (IOException e) { Loki.Kirjaa("historia: " + e.GetType().Name); }
        rivit.AddRange(h.Values.OrderByDescending(m => m.Aika));
    }
    public void Lisaa(Merkinta m)
    {
        lock (lukko)
        {
            rivit.RemoveAll(x => x.Id == m.Id);
            var i = rivit.FindIndex(x => x.Aika <= m.Aika); rivit.Insert(i < 0 ? rivit.Count : i, m);
            try { File.AppendAllText(Polut.Historia, JsonSerializer.Serialize(m, muoto) + "\n"); } catch (IOException e) { Loki.Kirjaa("historia: " + e.GetType().Name); }
        }
        Muuttui?.Invoke();
    }
    public void Poista(string id)
    {
        lock (lukko)
        {
            rivit.RemoveAll(x => x.Id == id);
            try
            {
                foreach (var p in new[] { ".wav", ".pcm" }) File.Delete(Path.Combine(Polut.Aanet, id + p));
                Polut.Kirjoita(Polut.Historia, System.Text.Encoding.UTF8.GetBytes(string.Concat(Enumerable.Reverse(rivit).Select(m => JsonSerializer.Serialize(m, muoto) + "\n"))));
            }
            catch (IOException e) { Loki.Kirjaa("rivin poisto: " + e.GetType().Name); }
        }
        Muuttui?.Invoke();
    }
    public void Tyhjenna()
    {
        lock (lukko)
        {
            rivit.Clear();
            try { File.Delete(Polut.Historia); foreach (var u in Directory.GetFiles(Polut.Aanet)) File.Delete(u); } catch (IOException e) { Loki.Kirjaa("historian tyhjennys: " + e.GetType().Name); }
        }
        Muuttui?.Invoke();
    }
    public static string? Aanitiedosto(string id)
    {
        foreach (var p in new[] { ".wav", ".pcm" }) { var u = Path.Combine(Polut.Aanet, id + p); if (File.Exists(u)) return u; }
        return null;
    }
    /// <summary>Tekstit säilyvät, äänet valitun ajan. 0 = vain epäonnistuneet, kunnes ne tunnistetaan uudelleen.
    /// Ääneen, jolla ei ole vielä riviä, ei kosketa: se on kesken tai odottaa palautusta.</summary>
    public void Siivoa(int paivia)
    {
        var r = Rivit; var tunnetut = r.Select(m => m.Id).ToHashSet(); var epaonnistuneet = r.Where(m => m.Lahde == "virhe").Select(m => m.Id).ToHashSet(); var raja = DateTime.UtcNow.AddDays(-paivia);
        foreach (var u in Directory.GetFiles(Polut.Aanet))
        {
            var id = Path.GetFileNameWithoutExtension(u);
            if (!tunnetut.Contains(id) && u.EndsWith(".pcm") || paivia == 0 && epaonnistuneet.Contains(id)) continue;
            try { if (File.GetLastWriteTimeUtc(u) < raja) File.Delete(u); } catch (IOException) { }
        }
    }
    /// <summary>Ääni, jolla ei ole riviä: sovellus tai kone sammui kesken sanelun.</summary>
    public List<string> KeskenJaaneet()
    {
        var on = Rivit.Select(r => r.Id).ToHashSet();
        return [.. Directory.GetFiles(Polut.Aanet, "*.pcm").Select(p => Path.GetFileNameWithoutExtension(p)).Where(i => !on.Contains(i)).Order()];
    }
}
