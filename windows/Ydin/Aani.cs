namespace Kuiskain.Ydin;

/// <summary>Kaikki ääni on 16 kHz, mono, 16 bittiä (pieni tavujärjestys): 32 000 tavua sekunnissa.</summary>
public static class Aani
{
    public const int Taajuus = 16000, TavuaSekunnissa = 32000;

    public static float Rms(ReadOnlySpan<byte> d)
    {
        var n = d.Length / 2; if (n == 0) return 0;
        double s = 0;
        for (var i = 0; i < n; i++) { var f = BitConverter.ToInt16(d[(i * 2)..]) / 32768.0; s += f * f; }
        return (float)Math.Sqrt(s / n);
    }
    public static float[] Liukuluvuiksi(ReadOnlySpan<byte> d)
    {
        var u = new float[d.Length / 2];
        for (var i = 0; i < u.Length; i++) u[i] = BitConverter.ToInt16(d[(i * 2)..]) / 32768f;
        return u;
    }
    public static byte[] Tavuiksi(ReadOnlySpan<float> x)
    {
        var u = new byte[x.Length * 2];
        for (var i = 0; i < x.Length; i++) BitConverter.TryWriteBytes(u.AsSpan(i * 2), (short)Math.Clamp(MathF.Round(x[i] * 32767f), -32768f, 32767f));
        return u;
    }

    public static byte[] Wav(ReadOnlySpan<byte> pcm, int taajuus = Taajuus)
    {
        using var m = new MemoryStream(); using var w = new BinaryWriter(m);
        w.Write("RIFF"u8); w.Write(36 + pcm.Length); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(taajuus); w.Write(taajuus * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(pcm.Length); w.Write(pcm); w.Flush();
        return m.ToArray();
    }
    /// <summary>Lukee raakaäänen (.pcm) tai 16 kHz:n mono-wavin. Muu muoto palauttaa null.</summary>
    public static byte[]? Lue(string polku)
    {
        try
        {
            var d = File.ReadAllBytes(polku);
            if (Path.GetExtension(polku).Equals(".pcm", StringComparison.OrdinalIgnoreCase)) return d;
            if (d.Length < 44 || !d.AsSpan(0, 4).SequenceEqual("RIFF"u8)) return null;
            var ok = false;
            for (var i = 12; i + 8 <= d.Length;)
            {
                var koko = BitConverter.ToInt32(d, i + 4); if (koko < 0) return null;
                if (d.AsSpan(i, 4).SequenceEqual("fmt "u8)) ok = BitConverter.ToInt16(d, i + 10) == 1 && BitConverter.ToInt32(d, i + 12) == Taajuus && BitConverter.ToInt16(d, i + 22) == 16;
                if (d.AsSpan(i, 4).SequenceEqual("data"u8)) return ok ? d.AsSpan(i + 8, Math.Min(koko, d.Length - i - 8)).ToArray() : null;
                i += 8 + koko + (koko & 1);
            }
            return null;
        }
        catch (IOException) { return null; }
    }
    /// <summary>Raakaäänestä wav. Raaka poistetaan vasta, kun wav on valmis.</summary>
    public static void Pakkaa(string raaka)
    {
        try
        {
            var d = File.ReadAllBytes(raaka); if (d.Length < 3200) return;
            Polut.Kirjoita(Path.ChangeExtension(raaka, ".wav"), Wav(d)); File.Delete(raaka);
        }
        catch (IOException e) { Loki.Kirjaa("pakkaus: " + e.GetType().Name); }
    }
}

/// <summary>Muuntaa mikrofonin oman muodon (esim. 48 kHz stereo) sanelun muotoon palasina. Alipäästösuodin estää laskostumisen.</summary>
public sealed class Taajuusmuunnin
{
    readonly double askel; readonly int puoli; readonly double raja;
    readonly List<float> jono = []; double kohta; long alku;         // jono[0] on näyte numero alku
    readonly float[][] suodin; const int Vaiheita = 128;

    public Taajuusmuunnin(int sisaan)
    {
        askel = sisaan / (double)Aani.Taajuus;
        raja = Math.Min(1.0, 1.0 / askel) * 0.92;                    // osuus sisääntulon Nyquist-taajuudesta
        puoli = (int)Math.Ceiling(16 / raja);
        suodin = new float[Vaiheita + 1][];
        for (var v = 0; v <= Vaiheita; v++)
        {
            var h = new float[2 * puoli]; double summa = 0; var os = v / (double)Vaiheita;
            for (var i = 0; i < h.Length; i++)
            {
                var x = i - puoli + 1 - os; var ikkuna = 0.42 + 0.5 * Math.Cos(Math.PI * x / puoli) + 0.08 * Math.Cos(2 * Math.PI * x / puoli);
                var s = Math.Abs(x) < 1e-9 ? raja : Math.Sin(Math.PI * raja * x) / (Math.PI * x);
                h[i] = Math.Abs(x) >= puoli ? 0 : (float)(s * ikkuna); summa += h[i];
            }
            for (var i = 0; i < h.Length; i++) h[i] /= (float)summa;
            suodin[v] = h;
        }
        jono.AddRange(new float[puoli]); alku = -puoli;
    }
    public float[] Syota(ReadOnlySpan<float> x)
    {
        foreach (var f in x) jono.Add(f);
        var ulos = new List<float>((int)(x.Length / askel) + 2);
        while (true)
        {
            var n = (long)Math.Floor(kohta); var eka = (int)(n - puoli + 1 - alku);
            if (eka + 2 * puoli > jono.Count) break;
            var h = suodin[(int)Math.Round((kohta - n) * Vaiheita)]; double s = 0;
            for (var i = 0; i < h.Length; i++) s += h[i] * jono[eka + i];
            ulos.Add((float)s); kohta += askel;
        }
        var pois = (int)((long)Math.Floor(kohta) - puoli + 1 - alku);
        if (pois > 4096) { jono.RemoveRange(0, pois); alku += pois; }
        return [.. ulos];
    }
}
