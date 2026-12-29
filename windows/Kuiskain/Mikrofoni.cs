using System.Media;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Kuiskain.Ydin;

namespace Kuiskain;

/// <summary>Äänitys Windowsin jaetussa tilassa laitteen omassa muodossa. Muunnos 16 kHz:iin tehdään itse, koska oma muoto toimii kaikissa laitteissa.</summary>
sealed class Mikrofoni(Asetukset asetukset) : IMikrofoni
{
    readonly Lock lukko = new(); WasapiRecorder? w; MMDevice? laite; bool lopetettu; readonly TaskCompletionSource pysahtyi = new(TaskCreationOptions.RunContinuationsAsynchronously); Task avaus = Task.CompletedTask;

    public static List<(string Id, string Nimi)> Kaikki()
    {
        try { using var e = new MMDeviceEnumerator(); return [.. e.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active).Select(d => { using (d) return (d.ID, d.FriendlyName); })]; }
        catch (Exception x) { Loki.Kirjaa("mikrofonien haku: " + x.GetType().Name); return []; }
    }
    static MMDevice? Valitse(string? id)
    {
        using var e = new MMDeviceEnumerator();
        if (id != null) try { var d = e.GetDevice(id); if (d.State == DeviceState.Active) return d; d.Dispose(); } catch (Exception) { /* irrotettu: oletus */ }
        return e.HasDefaultAudioEndpoint(DataFlow.Capture, Role.Communications) ? e.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications) : e.HasDefaultAudioEndpoint(DataFlow.Capture, Role.Console) ? e.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console) : null;
    }

    public void Aloita(bool oletus, Action alkoi, Action<byte[]> aani, Action<VirheLaji> virhe)
    {
        var id = oletus ? null : asetukset.T.Mikrofoni;
        avaus = Task.Run(() =>
        {
            try
            {
                lock (lukko)
                {
                    if (lopetettu) { pysahtyi.TrySetResult(); return; }
                    laite = Valitse(id); if (laite == null) { pysahtyi.TrySetResult(); virhe(VirheLaji.EiMikrofonia); return; }
                    w = new WasapiRecorderBuilder().WithDevice(laite).WithSharedMode().WithEventSync().Build();
                    var tama = w; Func<ReadOnlySpan<byte>, float[]>? lue = null; Taajuusmuunnin? muunnin = null; var eka = true; var hylatty = false;
                    w.DataAvailable += (puskuri, liput, _, _) =>
                    {
                        if (puskuri.Length == 0 || hylatty) return;
                        if (lue == null)
                        {
                            var muoto = tama.WaveFormat; lue = Lukija(muoto);
                            if (lue == null) { hylatty = true; Loki.Kirjaa("mikrofonin muoto ei kelpaa: " + muoto); virhe(VirheLaji.EiMikrofonia); return; }
                            muunnin = new(muoto.SampleRate);
                        }
                        if (eka) { eka = false; alkoi(); }
                        var x = lue(puskuri); if (liput.HasFlag(AudioClientBufferFlags.Silent)) Array.Clear(x);
                        var u = muunnin!.Syota(x); if (u.Length > 0) aani(Aani.Tavuiksi(u));
                    };
                    w.RecordingStopped += (_, a) => { pysahtyi.TrySetResult(); bool oma; lock (lukko) oma = lopetettu; if (!oma) { Loki.Kirjaa("äänitys katkesi: " + (a.Exception?.GetType().Name ?? "-")); virhe(VirheLaji.EiYhteytta); } };
                    w.StartRecording();
                }
            }
            catch (Exception e) { Loki.Kirjaa($"mikrofoni ei aukea: {e.GetType().Name} 0x{e.HResult:X8}"); pysahtyi.TrySetResult(); virhe(VirheLaji.EiMikrofonia); }
        });
    }
    static Func<ReadOnlySpan<byte>, float[]>? Lukija(WaveFormat f)
    {
        int k = f.Channels, b = f.BitsPerSample / 8; var luku = f.Encoding == WaveFormatEncoding.IeeeFloat || (f is WaveFormatExtensible x && x.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71"));
        if (k < 1 || (luku ? b != 4 : b is not (2 or 3 or 4))) return null;
        float Nayte(ReadOnlySpan<byte> d) => luku ? BitConverter.ToSingle(d) : b switch { 2 => BitConverter.ToInt16(d) / 32768f, 3 => ((d[0] << 8 | d[1] << 16 | d[2] << 24) >> 8) / 8388608f, _ => BitConverter.ToInt32(d) / 2147483648f };
        return d =>
        {
            var u = new float[d.Length / (k * b)];
            for (var i = 0; i < u.Length; i++) { float s = 0; for (var c = 0; c < k; c++) s += Nayte(d[((i * k + c) * b)..]); u[i] = s / k; }
            return u;
        };
    }
    public async Task Lopeta()
    {
        await avaus.ConfigureAwait(false);
        WasapiRecorder? c; lock (lukko) { if (lopetettu) { c = null; } else { lopetettu = true; c = w; } }
        if (c != null) await Task.Run(() => { try { c.StopRecording(); } catch (Exception) { pysahtyi.TrySetResult(); } }).ConfigureAwait(false); else if (w == null) pysahtyi.TrySetResult();
        await Task.WhenAny(pysahtyi.Task, Task.Delay(1500)).ConfigureAwait(false);
        if (c != null) _ = Task.Run(() => { try { c.Dispose(); laite?.Dispose(); } catch (Exception) { } });
    }
}

/// <summary>Lyhyet merkkiäänet tehdään koodilla, joten äänitiedostoja ei tarvita.</summary>
sealed class Merkkiaanet : IMerkkiaanet
{
    static SoundPlayer Tee(params (double Hz, double S)[] a)
    {
        const int f = 44100; var x = new List<float>();
        foreach (var (hz, s) in a) for (var i = 0; i < s * f; i++) { var t = i / (double)f; x.Add((float)(0.16 * Math.Sin(2 * Math.PI * hz * t) * Math.Min(1, t / 0.004) * Math.Exp(-t * 5 / s))); }
        var p = new SoundPlayer(new MemoryStream(Aani.Wav(Aani.Tavuiksi([.. x]), f))); p.Load(); return p;
    }
    readonly SoundPlayer alku = Tee((880, 0.09)), loppu = Tee((587, 0.11)), virhe = Tee((330, 0.12), (247, 0.18));
    static void Soita(SoundPlayer p) { try { p.Play(); } catch (Exception) { /* ei kaiutinta */ } }
    public void Alku() => Soita(alku); public void Loppu() => Soita(loppu); public void Virhe() => Soita(virhe);
}
