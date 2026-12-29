namespace Kuiskain.Ydin;

/// <summary>Jokaisella sanelulla on oma mikrofoniolionsa, joten edellisen lopetus ei voi koskea seuraavaan.</summary>
public interface IMikrofoni
{
    /// <summary>oletus = ohita valittu mikrofoni ja käytä koneen oletusta. Kutsut tulevat mistä tahansa säikeestä.</summary>
    void Aloita(bool oletus, Action alkoi, Action<byte[]> aani, Action<VirheLaji> virhe);
    /// <summary>Valmis vasta, kun viimeinenkin ääni on toimitettu.</summary>
    Task Lopeta();
}
public enum LiitosTulos { Liitetty, Leikepoydalla, EiOnnistunut }
public interface ILiitos
{
    /// <summary>Ohjelma, johon käyttäjä juuri nyt kirjoittaa. 0 = ei tiedossa.</summary>
    uint Kohde();
    /// <summary>kohde = ohjelma, joka oli auki sanelun loppuessa. Jos auki on jo toinen, teksti jää leikepöydälle eikä mene väärään paikkaan.</summary>
    Task<LiitosTulos> Liita(string teksti, bool enter, uint kohde);
}
public interface IMerkkiaanet { void Alku(); void Loppu(); void Virhe(); }

public enum TilaLaji { Valmis, Aanittaa, Kasittelee, Viesti }
public sealed record Tila(TilaLaji Laji, string Viesti = "", bool Ok = true);

/// <summary>Sanelun koko kulku näppäimestä tekstiin. Kaikki kutsut samasta säikeestä (käyttöliittymä).</summary>
public sealed class Sanelija(Ymparisto y, Func<IMikrofoni> mikrofoni, ILiitos liitos, IMerkkiaanet aanet, SynchronizationContext saie)
{
    public Tila Tila { get; private set; } = new(TilaLaji.Valmis);
    public float[] Tasot { get; } = new float[26];
    public DateTime AanitysAlkoi { get; private set; }
    public bool Kasivapaa { get; private set; }
    public bool Varalla { get; private set; }
    public bool Kaytossa { get; set; }
    public bool Aanittaa => nykyinen != null;
    public event Action? Muuttui; public event Action? TasoMuuttui;
    public Action? MikrofoniEstetty;            // avaa asetukset

    SaneluKerta? nykyinen; IMikrofoni? mikki; Task jono = Task.CompletedTask; int kesken, viestiNro, uusia; bool ohitaYlos; DateTime viimeksiAanta, viimeksiPuskuri;
    /// <summary>Testit lyhentävät näitä.</summary>
    public TimeSpan HiljaisuusRaja = TimeSpan.FromSeconds(60), PisinSanelu = TimeSpan.FromMinutes(30), MikkiVahti = TimeSpan.FromSeconds(2.5), ViestinAika = TimeSpan.FromSeconds(2.6);

    AsetusTiedot A => y.Asetukset.T; Tekstit K => Tekstit.Nyt;
    void Post(Action a) => saie.Post(_ => a(), null);

    // ---- näppäimet
    public void Alas()
    {
        if (!Kaytossa) return;
        if (nykyinen != null) { ohitaYlos = true; if (Kasivapaa) Lopeta(); } else { ohitaYlos = false; Aloita(false); }
    }
    public void Ylos(double kesto)
    {
        if (ohitaYlos) { ohitaYlos = false; return; }
        if (nykyinen == null) return;
        if (kesto >= 0.3) Lopeta();
        else if (A.NopeaPainallus) { Kasivapaa = true; Muuttui?.Invoke(); }
        else Pikanappain();                     // vahinkopainallus
    }
    public void Vaihda() { if (!Kaytossa) return; if (nykyinen != null) Lopeta(); else Aloita(true); }
    /// <summary>Pitonäppäin olikin osa toista pikanäppäintä: sanelu hylätään hiljaa.</summary>
    public void Pikanappain() { ohitaYlos = false; if (nykyinen is { } s && !Kasivapaa) { _ = Hylkaa(s, true); Aseta(new(kesken > 0 ? TilaLaji.Kasittelee : TilaLaji.Valmis)); } }

    // ---- sanelu
    void Aloita(bool kasivapaa)
    {
        SaneluKerta s;
        try { s = new SaneluKerta(y); } catch (IOException e) { Loki.Kirjaa("sanelu ei ala: " + e.GetType().Name); Nayta(K["levyVirhe"], false); return; }
        nykyinen = s; Kasivapaa = kasivapaa; AanitysAlkoi = viimeksiAanta = viimeksiPuskuri = DateTime.UtcNow; uusia = 0; Varalla = !s.KayttaaPilvea;
        Array.Clear(Tasot);
        s.Taso = r => Post(() =>
        {
            if (nykyinen != s) return;
            viimeksiPuskuri = DateTime.UtcNow; if (r > 0.004f) viimeksiAanta = DateTime.UtcNow;
            Array.Copy(Tasot, 1, Tasot, 0, Tasot.Length - 1); Tasot[^1] = r; TasoMuuttui?.Invoke();
        });
        Aseta(new(TilaLaji.Aanittaa)); KaynnistaAani(s, false, true); _ = Vahdi(s);
    }
    void KaynnistaAani(SaneluKerta s, bool oletus, bool merkki)
    {
        var m = mikrofoni(); mikki = m;
        m.Aloita(oletus, () => Post(() => { if (merkki && nykyinen == s && A.Aanimerkit) aanet.Alku(); }), s.Syota, v => Post(() =>
        {
            if (nykyinen != s || mikki != m) return;
            Loki.Kirjaa("mikrofoni: " + v);
            if (s.Kesto >= 0.5 || v != VirheLaji.EiMikrofonia) AaniKatkesi(s);
            else { _ = Hylkaa(s, true); Nayta(K["eiMikrofonia"], false); MikrofoniEstetty?.Invoke(); }
        }));
    }
    async Task Vahdi(SaneluKerta s)
    {
        while (true)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(500, MikkiVahti.TotalMilliseconds / 3))); if (nykyinen != s) return;
            var nyt = DateTime.UtcNow; var kesto = nyt - AanitysAlkoi;
            var v = !s.KayttaaPilvea && kesto.TotalSeconds > 0.4; if (v != Varalla) { Varalla = v; Muuttui?.Invoke(); }
            if (nyt - viimeksiPuskuri > MikkiVahti) { AaniKatkesi(s); continue; }
            // Unohtunut äänitys: teksti vain historiaan, ei siihen ohjelmaan, joka sattuu olemaan auki.
            // Koskee myös pohjassa pidettyä näppäintä: jos irrotus jäi kuulematta (lukitusnäyttö), mikrofoni ei jää päälle.
            if (nyt - viimeksiAanta > HiljaisuusRaja || kesto > PisinSanelu) Lopeta(liita: false);
        }
    }
    /// <summary>Mikrofoni lakkasi antamasta ääntä, esim. kuulokkeet irrotettiin: jatketaan koneen oletusmikrofonilla.</summary>
    void AaniKatkesi(SaneluKerta s)
    {
        uusia++; Loki.Kirjaa($"mikrofoni hiljeni, yritys {uusia}");
        if (uusia > 2) { if (s.Kesto > 0.5) Lopeta(); else { _ = Hylkaa(s, true); Nayta(K["mikkiEiVastaa"], false); } return; }
        _ = mikki?.Lopeta(); viimeksiPuskuri = DateTime.UtcNow; KaynnistaAani(s, true, false);
    }

    public void Lopeta(bool liita = true)
    {
        if (nykyinen is not { } s) return;
        nykyinen = null; Kasivapaa = false; kesken++; Aseta(new(TilaLaji.Kasittelee));
        jono = Loppuun(s, mikki!, jono, liita, liitos.Kohde());
    }
    async Task Loppuun(SaneluKerta s, IMikrofoni m, Task edellinen, bool liita, uint kohde)
    {
        await Task.Delay(120);                  // viimeinen tavu mukaan, vaikka näppäin nousee hieman aikaisin
        if (A.Aanimerkit) aanet.Loppu();
        var alku = Environment.TickCount64; Tulos? t = null; VirheLaji? virhe = null;
        await Task.WhenAny(m.Lopeta(), Task.Delay(3000));       // jumittunut mikrofoni ei saa jumittaa sanelua
        try { t = await s.Viimeistele(); }
        catch (TunnistusVirhe v) { virhe = v.Laji; }
        catch (Exception e) { virhe = VirheLaji.EiMallia; Loki.Kirjaa("tunnistus: " + e.GetType().Name + " " + e.Message); }
        var odotus = (Environment.TickCount64 - alku) / 1000.0;
        await edellinen;                        // peräkkäiset sanelut liitetään puhumisjärjestyksessä
        try { await Valmis(s, t, virhe, odotus, liita, kohde); } catch (Exception e) { Loki.Kirjaa("sanelun loppu: " + e); }
        kesken--; Palaa();
    }
    async Task Valmis(SaneluKerta s, Tulos? t, VirheLaji? virhe, double odotus, bool liita, uint kohde)
    {
        var kesto = s.Kesto;
        void Kirjaa(string teksti, string raaka, string lahde) => y.Historia.Lisaa(new(s.Id, s.Alku, kesto, teksti, raaka, lahde, odotus));
        if (t is { Teksti.Length: > 0 })
        {
            Kirjaa(t.Teksti, t.Raaka, t.Lahde); Talteen(s.Raakapolku, false);
            var l = liita ? await liitos.Liita(t.Teksti + (A.ValilyontiPeraan && !A.LahetaEnterilla ? " " : ""), A.LahetaEnterilla, kohde) : default;
            if (!liita) Nayta(K["hiljaistaTallessa"], true);
            else if (l == LiitosTulos.Leikepoydalla) Nayta(K["leikepoydalla"], true);
            else if (l == LiitosTulos.EiOnnistunut) Nayta(K["eiLiitetty"], false);
            else if (t.Syy is { } syy) { Loki.Kirjaa("varamalli käytössä: " + syy); Nayta(K.Varalla(syy), true); }
        }
        else if (virhe is null or VirheLaji.EiPuhetta)
        {
            if (kesto < 1.5) Poista(s.Raakapolku); else { Kirjaa("", "", "hiljainen"); Talteen(s.Raakapolku, false); }
            Nayta(K["eiPuhetta"], false);
        }
        else
        {
            Loki.Kirjaa($"sanelu {s.Id}: {virhe}"); Kirjaa("", "", "virhe"); Talteen(s.Raakapolku, true);
            if (A.Aanimerkit) aanet.Virhe(); Nayta(K.Virhe(virhe.Value) + K["aaniTallessa"], false);
        }
    }
    /// <summary>Ääni wav-tiedostoksi. Jos käyttäjä ei halua säilyttää ääniä, vain epäonnistuneen sanelun ääni jää, jotta sen voi tunnistaa uudelleen.</summary>
    void Talteen(string raaka, bool epaonnistui) { if (!epaonnistui && A.AanetPaivia == 0) Poista(raaka); else _ = Task.Run(() => Aani.Pakkaa(raaka)); }
    static void Poista(string p) { try { File.Delete(p); } catch (IOException) { } }

    /// <summary>Esc: mitään ei liitetä, mutta yli sekunnin sanelu jää historiaan, josta sen voi vielä palauttaa.</summary>
    public async void Peru()
    {
        if (nykyinen is not { } s) return;
        var k = s.Kesto; var talteen = k >= 1; ohitaYlos = true;
        var h = Hylkaa(s, !talteen); Nayta(K["peruttu"], true); await h;
        if (talteen) { y.Historia.Lisaa(new(s.Id, s.Alku, k, "", "", "peruttu", 0)); Talteen(s.Raakapolku, false); }
    }
    async Task Hylkaa(SaneluKerta s, bool poista)
    {
        nykyinen = null; Kasivapaa = false; var m = mikki;
        if (m != null) await Task.WhenAny(m.Lopeta(), Task.Delay(3000));
        s.Peru(); if (poista) Poista(s.Raakapolku);
    }

    // ---- tila
    void Aseta(Tila t) { viestiNro++; Tila = t; Muuttui?.Invoke(); }
    void Palaa() { if (nykyinen == null && Tila.Laji != TilaLaji.Viesti) Aseta(new(kesken > 0 ? TilaLaji.Kasittelee : TilaLaji.Valmis)); }
    public async void Nayta(string s, bool ok)
    {
        if (nykyinen != null) return;
        Aseta(new(TilaLaji.Viesti, s, ok)); var n = viestiNro;
        await Task.Delay(ViestinAika);
        if (viestiNro == n) Aseta(new(kesken > 0 ? TilaLaji.Kasittelee : TilaLaji.Valmis));
    }
    /// <summary>Vain näkymien kuvaamiseen.</summary>
    public void Testitila(Tila t, bool kasivapaa) { Kasivapaa = kasivapaa; AanitysAlkoi = DateTime.UtcNow.AddSeconds(-14); for (var i = 0; i < Tasot.Length; i++) Tasot[i] = 0.01f + 0.09f * MathF.Abs(MathF.Sin(i * 0.9f)); Aseta(t); TasoMuuttui?.Invoke(); }

    // ---- historia
    public async Task TunnistaUudelleen(Merkinta m)
    {
        if (Historia.Aanitiedosto(m.Id) is not { } u || await Task.Run(() => Aani.Lue(u)) is not { Length: > 0 } d) { Nayta(K["aaniPuuttuu"], false); return; }
        kesken++; Palaa();
        try
        {
            var t = await SaneluKerta.Uudelleen(y, d);
            y.Historia.Lisaa(m with { Kesto = d.Length / (double)Aani.TavuaSekunnissa, Teksti = t.Teksti, Raaka = t.Raaka, Lahde = t.Lahde, Odotus = 0 });
            if (A.AanetPaivia == 0) Poista(u); else if (u.EndsWith(".pcm")) Talteen(u, false);
            return;
        }
        catch (TunnistusVirhe v) { Nayta(K.Virhe(v.Laji), false); }
        catch (Exception e) { Loki.Kirjaa("uudelleen: " + e.GetType().Name); Nayta(K.Virhe(VirheLaji.EiMallia), false); }
        finally { kesken--; Palaa(); }
        if (u.EndsWith(".pcm")) Talteen(u, true);          // ei onnistunut: ääni jää odottamaan uutta yritystä
    }
    public async Task PalautaKeskeytyneet()
    {
        foreach (var id in y.Historia.KeskenJaaneet())
        {
            if (id == nykyinen?.Id) continue;
            var u = Path.Combine(Polut.Aanet, id + ".pcm"); var koko = new FileInfo(u).Length;
            if (koko <= Aani.TavuaSekunnissa) { Poista(u); continue; }
            var aika = DateTime.TryParseExact(id, "yyyy-MM-dd_HH-mm-ss-fff", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeLocal, out var a) ? new DateTimeOffset(a) : File.GetLastWriteTime(u);
            var m = new Merkinta(id, aika, koko / (double)Aani.TavuaSekunnissa, "", "", "virhe", 0);
            Loki.Kirjaa("palautetaan keskeytynyt sanelu " + id); y.Historia.Lisaa(m); await TunnistaUudelleen(m);
        }
    }
}
