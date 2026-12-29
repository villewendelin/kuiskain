namespace Kuiskain.Ydin;

/// <summary>Kaikki sovelluksen tiedot ovat käyttäjän omassa kansiossa. KUISKAIN_KANSIO ohittaa sen testeissä.</summary>
public static class Polut
{
    static string? juuri;
    public static string Juuri
    {
        get
        {
            if (juuri != null) return juuri;
            var y = Environment.GetEnvironmentVariable("KUISKAIN_KANSIO");
            Aseta(string.IsNullOrWhiteSpace(y) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kuiskain") : y);
            return juuri!;
        }
    }
    public static void Aseta(string kansio) { Directory.CreateDirectory(kansio); juuri = kansio; }
    public static string Asetukset => Path.Combine(Juuri, "asetukset.json");
    public static string Sanasto => Path.Combine(Juuri, "sanasto.json");
    public static string Historia => Path.Combine(Juuri, "historia.jsonl");
    public static string Avain => Path.Combine(Juuri, "avain.bin");
    public static string Malli => Path.Combine(Juuri, "malli.bin");
    public static string LokiTiedosto => Path.Combine(Juuri, "loki.txt");
    public static string Aanet { get { var u = Path.Combine(Juuri, "aanet"); Directory.CreateDirectory(u); return u; } }

    /// <summary>Kirjoittaa ensin väliaikaiseen tiedostoon, jotta sähkökatko ei jätä puolikasta tiedostoa.</summary>
    public static void Kirjoita(string polku, byte[] sisalto)
    {
        var v = polku + ".uusi";
        File.WriteAllBytes(v, sisalto);
        File.Move(v, polku, overwrite: true);
    }
}

public static class Loki
{
    static readonly Lock lukko = new();
    /// <summary>Lokiin ei koskaan saneltua tekstiä eikä avainta.</summary>
    public static void Kirjaa(string s)
    {
        try
        {
            lock (lukko)
            {
                var u = Polut.LokiTiedosto;
                if (File.Exists(u) && new FileInfo(u).Length > 1_000_000) File.Delete(u);
                File.AppendAllText(u, $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ} {s}\n");
            }
        }
        catch { /* loki ei saa kaataa sanelua */ }
    }
}
