namespace Kuiskain.Ydin;

public sealed record Tulos(string Raaka, string Teksti, string Lahde, VirheLaji? Syy = null);

/// <summary>Mitä yksi sanelu tarvitsee ympäristöltään.</summary>
public sealed class Ymparisto
{
    public required Asetukset Asetukset; public required Sanasto Sanasto; public required Historia Historia; public required IAvainsailo Avain; public required IPaikallinen Paikallinen;
    public Func<bool> VerkkoPaalla = () => true;
    public string Siisti(string raaka) => Siistija.Kaikki(raaka, Asetukset.T, Sanasto.T.Korvaukset);
}

/// <summary>Yhden sanelun kulku: ääni tallessa levyllä koko ajan, pilvi puheen aikana, oman koneen malli, jos pilvi ei vastaa.</summary>
public sealed class SaneluKerta
{
    public string Id { get; } public DateTimeOffset Alku { get; } = DateTimeOffset.Now; public string Raakapolku { get; }
    readonly Ymparisto y; readonly Lock lukko = new(); readonly MemoryStream kaikki = new(); readonly FileStream levy; readonly PilviYhteys? pilvi; readonly VirheLaji? syy;
    readonly List<byte> puskuri = [], tasopuskuri = []; readonly List<string> sanat; readonly string kieli; float huippu; bool suljettu;
    public Action<float>? Taso;
    public double Kesto { get { lock (lukko) return kaikki.Length / (double)Aani.TavuaSekunnissa; } }
    public bool KayttaaPilvea => pilvi is { OnJumissa: false };

    public SaneluKerta(Ymparisto y)
    {
        this.y = y; sanat = y.Sanasto.Mallille(); kieli = y.Asetukset.T.Kieli;
        Id = Alku.ToString("yyyy-MM-dd_HH-mm-ss-fff", System.Globalization.CultureInfo.InvariantCulture);
        Raakapolku = Path.Combine(Polut.Aanet, Id + ".pcm");
        levy = new FileStream(Raakapolku, FileMode.Create, FileAccess.Write, FileShare.Read, 1);
        if (y.Asetukset.T.OnPilvi)
        {
            if (y.Avain.Lue() is not { } a) syy = VirheLaji.EiAvainta;
            else if (!y.VerkkoPaalla()) syy = VirheLaji.EiYhteytta;
            else pilvi = new(a, kieli, sanat);
        }
        if (!y.Paikallinen.Onko) return;
        if (pilvi == null) y.Paikallinen.LataaValmiiksi();
        else _ = Task.Delay(1600).ContinueWith(_ => { bool auki; lock (lukko) auki = !suljettu; if (auki && pilvi.OnJumissa) y.Paikallinen.LataaValmiiksi(); }, TaskScheduler.Default);
    }

    public void Syota(byte[] d)
    {
        var tasot = new List<float>();
        lock (lukko)
        {
            if (suljettu) return;
            kaikki.Write(d); puskuri.AddRange(d); tasopuskuri.AddRange(d);
            try { levy.Write(d); } catch (IOException) { /* levy täynnä: sanelu jatkuu muistista */ }
            while (tasopuskuri.Count >= 1024) { var r = Aani.Rms(tasopuskuri.GetRange(0, 1024).ToArray()); tasopuskuri.RemoveRange(0, 1024); huippu = Math.Max(huippu, r); tasot.Add(r); }
            // Ensimmäinen sekunti odottaa koneella, jotta vahinkopainallus (Ctrl+C) ei lähetä ääntä minnekään.
            while (kaikki.Length >= Aani.TavuaSekunnissa && puskuri.Count >= 3200) { pilvi?.Syota([.. puskuri.GetRange(0, 3200)]); puskuri.RemoveRange(0, 3200); }
        }
        foreach (var r in tasot) Taso?.Invoke(r);
    }
    void SuljeLevy() { suljettu = true; levy.Dispose(); }
    public void Peru() { pilvi?.Peru(); Taso = null; lock (lukko) SuljeLevy(); }

    public async Task<Tulos> Viimeistele()
    {
        byte[] loppu, data; float h;
        lock (lukko) { SuljeLevy(); loppu = [.. puskuri, .. new byte[3200]]; data = kaikki.ToArray(); h = huippu; }
        Taso = null;
        if (data.Length <= 6400 || h <= 0.0025f) { pilvi?.Peru(); throw new TunnistusVirhe(VirheLaji.EiPuhetta); }
        var s = syy;
        if (pilvi != null)
        {
            if (pilvi.OnJumissa && !pilvi.OnVirhe) { pilvi.Peru(); s = VirheLaji.EiYhteytta; }
            else
                try
                {
                    var r = await pilvi.Viimeistele(loppu, TimeSpan.FromSeconds(data.Length / (double)Aani.TavuaSekunnissa > 60 ? 4 : 2.5));
                    return r.Length > 0 ? new(r, y.Siisti(r), "pilvi") : throw new TunnistusVirhe(VirheLaji.EiPuhetta);
                }
                catch (TunnistusVirhe v) when (v.Laji != VirheLaji.EiPuhetta) { s = v.Laji; }
        }
        return await Omalla(y, data, kieli, sanat, s);
    }
    static async Task<Tulos> Omalla(Ymparisto y, byte[] data, string kieli, List<string> sanat, VirheLaji? s)
    {
        if (!y.Paikallinen.Onko) throw new TunnistusVirhe(s ?? VirheLaji.EiMallia);       // kerro oikea syy (avain, netti), ei varamallin puutetta
        var r = await y.Paikallinen.Tunnista(data, kieli, sanat);
        return r.Length > 0 ? new(r, y.Siisti(r), "paikallinen", s) : throw new TunnistusVirhe(VirheLaji.EiPuhetta);
    }

    /// <summary>Valmiin äänen tunnistus uudelleen. Pilveen ääni syötetään suoraan, ei puheen tahdissa.</summary>
    public static async Task<Tulos> Uudelleen(Ymparisto y, byte[] data)
    {
        var sanat = y.Sanasto.Mallille(); var kieli = y.Asetukset.T.Kieli; VirheLaji? s = null;
        if (y.Asetukset.T.OnPilvi)
        {
            if (y.Avain.Lue() is not { } a) s = VirheLaji.EiAvainta;
            else if (!y.VerkkoPaalla()) s = VirheLaji.EiYhteytta;
            else
            {
                var p = new PilviYhteys(a, kieli, sanat);
                for (var i = 0; i < data.Length; i += 32000) p.Syota(data[i..Math.Min(i + 32000, data.Length)]);
                try { var r = await p.Viimeistele(new byte[3200], TimeSpan.FromSeconds(15 + data.Length / 320000.0)); if (r.Length > 0) return new(r, y.Siisti(r), "pilvi"); s = VirheLaji.EiPuhetta; }
                catch (TunnistusVirhe v) { s = v.Laji; }
            }
        }
        return await Omalla(y, data, kieli, sanat, s);
    }
}
