using System.Security.Cryptography;
using System.Text;
using Whisper.net;

namespace Kuiskain.Ydin;

public interface IPaikallinen
{
    bool Onko { get; }
    void LataaValmiiksi();
    Task<string> Tunnista(byte[] pcm, string kieli, IReadOnlyList<string> sanat);
}

/// <summary>Oman koneen malli (Whisper). Ladataan muistiin vain tarvittaessa ja vapautetaan, kun sitä ei ole käytetty hetkeen.</summary>
public sealed class Paikallinen(string malli) : IPaikallinen, IDisposable
{
    readonly SemaphoreSlim vuoro = new(1, 1);
    WhisperFactory? tehdas; long viimeksi;
    public bool Onko => File.Exists(malli);
    /// <summary>Asetetaan ohjelman alussa: valmistelee kirjaston tai heittää virheen, jos kone ei pysty ajamaan mallia.</summary>
    public static Action? Valmistele;

    public void LataaValmiiksi() => _ = Task.Run(async () => { await vuoro.WaitAsync(); try { Lataa(); } catch (Exception e) { Loki.Kirjaa("malli: " + e.GetType().Name); } finally { vuoro.Release(); } });
    void Lataa()
    {
        viimeksi = Environment.TickCount64;
        if (tehdas != null) return;
        if (!Onko) throw new TunnistusVirhe(VirheLaji.EiMallia);
        Valmistele?.Invoke();
        var t = Environment.TickCount64;
        tehdas = WhisperFactory.FromPath(malli);
        Loki.Kirjaa($"malli ladattu {(Environment.TickCount64 - t) / 1000.0:0.00} s"); _ = VapautaMyohemmin();
    }
    async Task VapautaMyohemmin()
    {
        while (true)
        {
            await Task.Delay(60_000); await vuoro.WaitAsync();
            try { if (tehdas == null) return; if (Environment.TickCount64 - viimeksi > 240_000) { tehdas.Dispose(); tehdas = null; Loki.Kirjaa("malli vapautettu muistista"); return; } }
            finally { vuoro.Release(); }
        }
    }
    /// <summary>Whisper käsittelee aina 30 sekuntia, vaikka sanelu kestäisi kolme. Lyhyt sanelu rajataan omaan pituuteensa (50 yksikköä sekunnissa).
    /// Neljän sekunnin varaus pitää tarkkuuden ennallaan: pienemmällä virheet lisääntyivät mittauksessa. Pitkässä sanelussa hyöty on pieni, joten sitä ei rajata.</summary>
    public static int? Aanikonteksti(int naytteita) => naytteita > 10 * 16000 ? null : (naytteita / 320 + 200 + 63) / 64 * 64;
    public async Task<string> Tunnista(byte[] pcm, string kieli, IReadOnlyList<string> sanat)
    {
        await vuoro.WaitAsync();
        try
        {
            return await Task.Run(async () =>
            {
                Lataa();
                var f = Aani.Liukuluvuiksi(pcm); if (f.Length < 17600) Array.Resize(ref f, 17600);        // Whisper vaatii yli sekunnin
                var b = tehdas!.CreateBuilder().WithThreads(Math.Clamp(Environment.ProcessorCount / 2, Math.Min(4, Environment.ProcessorCount), 8)).WithNoContext();
                if (Aanikonteksti(f.Length) is { } ikkuna) b = b.WithAudioContextSize(ikkuna);
                b = kieli == "auto" ? b.WithLanguageDetection() : b.WithLanguage(kieli);
                if (sanat.Count > 0) b = b.WithPrompt((kieli == "fi" ? "Sanelu suomeksi. " : "") + string.Join(", ", sanat.Take(45)) + ".");
                await using var p = b.Build(); var u = new StringBuilder();
                await foreach (var s in p.ProcessAsync(f)) u.Append(s.Text);
                viimeksi = Environment.TickCount64;
                return u.ToString().Trim();
            });
        }
        finally { vuoro.Release(); }
    }
    public void Dispose() { if (vuoro.Wait(3000)) try { tehdas?.Dispose(); tehdas = null; } finally { vuoro.Release(); } }
}

public static class MalliLataus
{
    public const string Osoite = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin";
    public const string Summa = "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2";
    public const long Koko = 574_041_195;

    /// <summary>Lataa mallin ja jatkaa siitä, mihin edellinen lataus jäi. Malli otetaan käyttöön vain, jos tarkistussumma täsmää.</summary>
    public static async Task Lataa(string kohde, IProgress<double> edistyminen, CancellationToken p, string osoite = Osoite, string summa = Summa, long koko = Koko)
    {
        var kesken = kohde + ".kesken";
        var levy = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(kohde))!);
        var on = File.Exists(kesken) ? new FileInfo(kesken).Length : 0;
        if (on > koko) { File.Delete(kesken); on = 0; }
        if (levy.AvailableFreeSpace < koko - on + 200_000_000) throw new IOException("levytila");
        if (on < koko)
        {
            using var h = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Kuiskain");
            using var pyynto = new HttpRequestMessage(HttpMethod.Get, osoite); if (on > 0) pyynto.Headers.Range = new(on, null);
            using var v = await h.SendAsync(pyynto, HttpCompletionOption.ResponseHeadersRead, p); v.EnsureSuccessStatusCode();
            if (v.StatusCode != System.Net.HttpStatusCode.PartialContent) on = 0;
            await using var s = await v.Content.ReadAsStreamAsync(p);
            await using var f = new FileStream(kesken, on > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write);
            var b = new byte[1 << 17]; long kerrottu = 0;
            while (true)
            {
                using var raja = CancellationTokenSource.CreateLinkedTokenSource(p); raja.CancelAfter(30_000);
                int n; try { n = await s.ReadAsync(b, raja.Token); } catch (OperationCanceledException) when (!p.IsCancellationRequested) { throw new IOException("lataus pysähtyi"); }
                if (n == 0) break;
                await f.WriteAsync(b.AsMemory(0, n), p); on += n;
                if (on - kerrottu > koko / 500) { kerrottu = on; edistyminen.Report(Math.Min(0.99, on / (double)koko)); }
            }
        }
        string saatu; await using (var f = File.OpenRead(kesken)) saatu = Convert.ToHexStringLower(await SHA256.HashDataAsync(f, p));
        if (saatu != summa) { File.Delete(kesken); throw new InvalidDataException("tarkistussumma"); }
        File.Move(kesken, kohde, true); edistyminen.Report(1);
    }
}

public static class Paivitys
{
    public const string Sivu = "https://github.com/villewendelin/kuiskain/releases/latest";
    public const string Ohjeet = "https://github.com/villewendelin/kuiskain/blob/main/";
    public const string Rajapinta = "https://api.github.com/repos/villewendelin/kuiskain/releases/latest";
    /// <summary>Palauttaa uuden version numeron tai null. Sovellus ei asenna mitään itse.</summary>
    public static async Task<string?> Uusi(Version nyt, string rajapinta = Rajapinta)
    {
        try
        {
            using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(10) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Kuiskain");
            using var j = System.Text.Json.JsonDocument.Parse(await h.GetStringAsync(rajapinta));
            var t = j.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v');
            return Version.TryParse(t, out var v) && new Version(v.Major, v.Minor, Math.Max(v.Build, 0)) > new Version(nyt.Major, nyt.Minor, Math.Max(nyt.Build, 0)) ? t : null;
        }
        catch (Exception e) { Loki.Kirjaa("versiotarkistus: " + e.GetType().Name); return null; }
    }
}
