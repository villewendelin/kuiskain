using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace Kuiskain.Ydin;

public enum VirheLaji { EiYhteytta, AikaLoppui, EiAvainta, AvainEiKelpaa, KiintioLoppui, EiMallia, EiPuhetta, EiMikrofonia, SuoritinEiRiita }
public sealed class TunnistusVirhe(VirheLaji laji, string? tarkenne = null) : Exception(tarkenne == null ? laji.ToString() : $"{laji}: {tarkenne}") { public VirheLaji Laji => laji; }

/// <summary>Yksi sanelu = yksi yhteys. Ääni lähetetään jo puheen aikana, joten lopussa odotetaan vain viimeistä palaa.</summary>
public sealed class PilviYhteys
{
    public const string OletusOsoite = "wss://api.elevenlabs.io/v1/speech-to-text/realtime";
    public static string Osoite = OletusOsoite;          // testit vaihtavat tämän paikalliseen valepalvelimeen
    readonly Lock lukko = new();
    readonly ClientWebSocket ws = new();
    readonly CancellationTokenSource peruutus = new();
    readonly Channel<(byte[] Data, bool Loppu)> lahtevat = Channel.CreateUnbounded<(byte[], bool)>(new() { SingleReader = true });
    readonly TaskCompletionSource<string> tulos = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource avattu = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly long alku = Environment.TickCount64;
    readonly List<string> osat = [];
    TunnistusVirhe? virhe; bool valmisVastaanottoon, lopetettu, loppuLahetetty; long lahetetty; int vastaus;

    public bool OnVirhe { get { lock (lukko) return virhe != null; } }
    /// <summary>Yhteys ei ole auennut kohtuuajassa: netti on poikki, vaikka verkko näyttäisi olevan päällä.</summary>
    public bool OnJumissa { get { lock (lukko) return virhe != null || (!valmisVastaanottoon && Environment.TickCount64 - alku > 1500); } }

    public PilviYhteys(string avain, string kieli, IReadOnlyList<string> sanat)
    {
        _ = tulos.Task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        _ = avattu.Task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        var q = new StringBuilder(Osoite).Append("?model_id=scribe_v3_live");
        if (kieli != "auto") q.Append("&language_code=").Append(Uri.EscapeDataString(kieli));
        q.Append("&audio_format=pcm_16000&commit_strategy=manual");
        foreach (var s in sanat) q.Append("&keyterms=").Append(Uri.EscapeDataString(s));
        ws.Options.SetRequestHeader("xi-api-key", avain);
        ws.Options.CollectHttpResponseDetails = true;
        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        _ = Task.Run(() => AjaAsync(new Uri(q.ToString())));
    }

    async Task AjaAsync(Uri u)
    {
        var p = peruutus.Token;
        try
        {
            using (var raja = CancellationTokenSource.CreateLinkedTokenSource(p)) { raja.CancelAfter(8000); await ws.ConnectAsync(u, raja.Token); }
            var puskuri = new byte[16384]; using var viesti = new MemoryStream();
            while (true)
            {
                var r = await ws.ReceiveAsync(puskuri.AsMemory(), p);
                if (r.MessageType == WebSocketMessageType.Close) { Epaonnistui(new(VirheLaji.EiYhteytta, "palvelin sulki yhteyden")); return; }
                viesti.Write(puskuri, 0, r.Count);
                if (viesti.Length > 8 << 20) { Epaonnistui(new(VirheLaji.EiYhteytta, "liian pitkä vastaus")); return; }
                if (!r.EndOfMessage) continue;
                if (r.MessageType == WebSocketMessageType.Text) Viesti(viesti.GetBuffer().AsMemory(0, (int)viesti.Length));
                viesti.SetLength(0);
            }
        }
        catch (OperationCanceledException) when (p.IsCancellationRequested) { }
        catch (Exception e)
        {
            var kelpaa = ws.HttpStatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
            Epaonnistui(kelpaa ? new(VirheLaji.EiYhteytta, e.GetType().Name + (ws.HttpStatusCode != 0 ? " " + (int)ws.HttpStatusCode : "")) : new(VirheLaji.AvainEiKelpaa));
        }
    }

    void Viesti(ReadOnlyMemory<byte> d)
    {
        string tyyppi = "", teksti = "", selite = "";
        try
        {
            using var j = JsonDocument.Parse(d); if (j.RootElement.ValueKind != JsonValueKind.Object) return;
            string S(string n) => j.RootElement.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            tyyppi = S("message_type"); teksti = S("text").Trim(); selite = S("error"); if (selite.Length == 0) selite = S("message");
        }
        catch (JsonException) { return; }

        if (tyyppi == "session_started") { lock (lukko) valmisVastaanottoon = true; avattu.TrySetResult(); _ = Task.Run(LahetaAsync); }
        else if (tyyppi == "partial_transcript") { }
        else if (tyyppi.StartsWith("committed_transcript", StringComparison.Ordinal))
        {
            int n; bool lyhyt;
            lock (lukko)
            {
                if (teksti.Length > 0) osat.Add(teksti);
                if (!loppuLahetetty) return;
                n = ++vastaus; lyhyt = lahetetty < 30 * Aani.TavuaSekunnissa;
            }
            // Yli 30 s sanelussa palvelu vahvistaa osia itse, joten odotetaan hetki, tuleeko vielä oikea loppu.
            if (lyhyt) Onnistui();
            else _ = Task.Delay(350).ContinueWith(_ => { bool uusin; lock (lukko) uusin = vastaus == n && !lopetettu; if (uusin) Onnistui(); }, TaskScheduler.Default);
        }
        else if (new[] { "auth", "quota", "error", "exceeded", "limit", "throttled", "overflow", "exhausted", "unaccepted" }.Any(tyyppi.Contains))
            Epaonnistui(tyyppi.Contains("auth") ? new(VirheLaji.AvainEiKelpaa) : tyyppi.Contains("quota") ? new(VirheLaji.KiintioLoppui) : new(VirheLaji.EiYhteytta, tyyppi + (selite.Length > 0 && selite != tyyppi ? ": " + selite[..Math.Min(selite.Length, 120)] : "")));
    }

    async Task LahetaAsync()
    {
        try
        {
            await foreach (var (d, loppu) in lahtevat.Reader.ReadAllAsync(peruutus.Token))
            {
                var s = $"{{\"message_type\":\"input_audio_chunk\",\"audio_base_64\":\"{Convert.ToBase64String(d)}\",\"commit\":{(loppu ? "true" : "false")},\"sample_rate\":16000}}";
                await ws.SendAsync(Encoding.UTF8.GetBytes(s), WebSocketMessageType.Text, true, peruutus.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Epaonnistui(new(VirheLaji.EiYhteytta, e.GetType().Name)); }
    }

    public void Syota(byte[] d, bool loppu = false)
    {
        lock (lukko)
        {
            if (lopetettu || virhe != null) return;
            lahetetty += d.Length; if (loppu) loppuLahetetty = true;
            lahtevat.Writer.TryWrite((d, loppu));
        }
    }

    public async Task<string> Viimeistele(byte[] jaljella, TimeSpan aika)
    {
        Syota(jaljella, loppu: true);
        try { return await tulos.Task.WaitAsync(aika); }
        catch (TimeoutException) { var v = new TunnistusVirhe(VirheLaji.AikaLoppui); Epaonnistui(v); throw v; }
        finally { Sulje(); }
    }
    public void Peru() => Sulje();

    void Onnistui() { string t; lock (lukko) t = string.Join(" ", osat); tulos.TrySetResult(t); }
    void Epaonnistui(TunnistusVirhe e)
    {
        lock (lukko) { if (lopetettu || virhe != null || tulos.Task.IsCompleted) return; virhe = e; }
        Loki.Kirjaa("pilvi: " + e.Message);
        avattu.TrySetException(e); tulos.TrySetException(e);
    }
    void Sulje()
    {
        lock (lukko) { if (lopetettu) return; lopetettu = true; }
        _ = Task.Run(async () =>
        {
            try { if (ws.State == WebSocketState.Open) { using var r = new CancellationTokenSource(500); await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, r.Token); } } catch (Exception) { }
            peruutus.Cancel(); ws.Dispose();
        });
    }

    /// <summary>Avaa yhteyden avaimella ja sulkee sen. Ääntä ei lähetetä. Palauttaa null, kun avain toimii.</summary>
    public static async Task<VirheLaji?> TestaaAvain(string avain)
    {
        var y = new PilviYhteys(avain, "auto", []);
        try { await y.avattu.Task.WaitAsync(TimeSpan.FromSeconds(8)); return null; }
        catch (TunnistusVirhe v) { return v.Laji; }
        catch (TimeoutException) { return VirheLaji.AikaLoppui; }
        finally { y.Sulje(); }
    }
}
