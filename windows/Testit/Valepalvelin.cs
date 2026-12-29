using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kuiskain.Testit;

public enum Kaytos { Normaali, EiVastaa, Katkaise, Virhe, Kiintio, VaaraAvain, EiLoppua, Osissa }

/// <summary>Paikallinen jäljitelmä ElevenLabsin suoratoistosta. Käytössä vain testeissä.</summary>
public sealed class Valepalvelin : IDisposable
{
    readonly TcpListener l = new(IPAddress.Loopback, 0); readonly CancellationTokenSource p = new();
    public Kaytos Kaytos; public Func<int, string> Teksti = n => $"Testilause numero {n}."; public int ViiveMs = 30;
    public int Yhteyksia, Loppuja; public long Tavuja; public string Kysely = "", Avain = ""; public readonly List<int> PalojenKoot = [];
    public string Osoite => $"ws://127.0.0.1:{((IPEndPoint)l.LocalEndpoint).Port}/v1/speech-to-text/realtime";
    public Valepalvelin(Kaytos k = Kaytos.Normaali) { Kaytos = k; l.Start(); _ = Task.Run(async () => { try { while (true) { var c = await l.AcceptTcpClientAsync(p.Token); _ = Task.Run(() => Hoida(c)); } } catch (Exception) { } }); }

    async Task Hoida(TcpClient c)
    {
        try
        {
            using var _ = c; var s = c.GetStream(); var n = Interlocked.Increment(ref Yhteyksia);
            var otsikko = new StringBuilder(); var b = new byte[1];
            while (!otsikko.ToString().EndsWith("\r\n\r\n")) { if (await s.ReadAsync(b, p.Token) == 0) return; otsikko.Append((char)b[0]); }
            var rivit = otsikko.ToString().Split("\r\n"); Kysely = rivit[0].Split(' ')[1];
            string O(string x) => rivit.FirstOrDefault(r => r.StartsWith(x + ":", StringComparison.OrdinalIgnoreCase))?[(x.Length + 1)..].Trim() ?? "";
            Avain = O("xi-api-key");
            if (Kaytos == Kaytos.EiVastaa) { await Task.Delay(-1, p.Token); return; }
            if (Kaytos == Kaytos.VaaraAvain) { await s.WriteAsync("HTTP/1.1 401 Unauthorized\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray()); return; }
            var hyv = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(O("Sec-WebSocket-Key") + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {hyv}\r\n\r\n"));
            using var w = WebSocket.CreateFromStream(s, new WebSocketCreationOptions { IsServer = true });
            Task L(object o) => w.SendAsync(JsonSerializer.SerializeToUtf8Bytes(o), WebSocketMessageType.Text, true, p.Token);
            await L(new { message_type = "session_started", session_id = "vale" });
            if (Kaytos == Kaytos.Virhe) { await Task.Delay(100); await L(new { message_type = "transcriber_error", error = "vika palvelussa" }); }
            if (Kaytos == Kaytos.Kiintio) { await Task.Delay(100); await L(new { message_type = "quota_exceeded", error = "You have exceeded your quota" }); }
            var pk = new byte[65536]; var v = new MemoryStream(); long saatu = 0; var osa = 0;
            while (true)
            {
                var r = await w.ReceiveAsync(pk.AsMemory(), p.Token); if (r.MessageType == WebSocketMessageType.Close) return;
                v.Write(pk, 0, r.Count); if (!r.EndOfMessage) continue;
                using var j = JsonDocument.Parse(v.ToArray()); v.SetLength(0);
                var d = Convert.FromBase64String(j.RootElement.GetProperty("audio_base_64").GetString()!); saatu += d.Length; Interlocked.Add(ref Tavuja, d.Length); lock (PalojenKoot) PalojenKoot.Add(d.Length);
                if (Kaytos == Kaytos.Katkaise && saatu > 32000) { c.Client.Close(0); return; }
                // Oikea palvelu vahvistaa pitkän sanelun osia itse noin 30 sekunnin välein.
                if (Kaytos == Kaytos.Osissa && saatu / (30 * 32000) > osa) { osa++; await L(new { message_type = "committed_transcript", text = $"Osa {osa}." }); }
                if (!j.RootElement.GetProperty("commit").GetBoolean()) { if (osa == 0) await L(new { message_type = "partial_transcript", text = "ke" }); continue; }
                Interlocked.Increment(ref Loppuja); if (Kaytos == Kaytos.EiLoppua) continue;
                await Task.Delay(ViiveMs);
                if (Kaytos == Kaytos.Osissa) { await L(new { message_type = "committed_transcript", text = $"Osa {osa + 1}." }); await Task.Delay(150); await L(new { message_type = "committed_transcript", text = "Loppu." }); }
                else await L(new { message_type = "committed_transcript", text = Teksti(n) });
            }
        }
        catch (Exception) { }
    }
    public void Dispose() { p.Cancel(); l.Stop(); }
}
