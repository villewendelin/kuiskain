using System.Net.NetworkInformation;
using System.Runtime.Intrinsics.X86;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Kuiskain;

/// <summary>Kokoaa osat yhteen: asetukset, näppäimet, sanelun kulun, ikkunat ja ilmaisinalueen kuvakkeen.</summary>
sealed class Sovellus : Application
{
    public static Sovellus Nyt => (Sovellus)Current;
    public static string Versio => typeof(Sovellus).Assembly.GetName().Version!.ToString(3);
    public Ymparisto Y { get; } public Sanelija S { get; } public MalliTila Malli { get; } public Liitos Liitos { get; } public Nappainkoukku? Koukku { get; private set; } public Pikkuikkuna Pikku { get; } public Paaikkuna? Paaikkuna { get; private set; } public Ilmaisin? Ilmaisin { get; private set; }
    public event Action? TiedotMuuttuivat; public string? UusiVersio { get; set; } public bool Kuvataan;
    readonly Paikallinen paikallinen; readonly Func<IMikrofoni> mikki; bool kokeilu; DateTime versioKatsottu = DateTime.MinValue;

    public Sovellus(Func<IMikrofoni>? testimikki = null)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown; ThemeMode = ThemeMode.System;
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new("pack://application:,,,/Kuiskain;component/Tyylit.xaml") });
        DispatcherUnhandledException += (_, e) => { Loki.Kirjaa("virhe: " + e.Exception.GetType().Name + " " + e.Exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim()); e.Handled = true; };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        paikallinen = new(Polut.Malli); Paikallinen.Valmistele = ValmisteleMalli;
        Y = new() { Asetukset = new(), Sanasto = new(), Historia = new(), Avain = new Avainsailo(), Paikallinen = paikallinen, VerkkoPaalla = NetworkInterface.GetIsNetworkAvailable };
        Tekstit.Valitse(Y.Asetukset.T.Kayttoliittyma); mikki = testimikki ?? (() => new Mikrofoni(Y.Asetukset));
        Malli = new(Ilmoita, paikallinen.Dispose); Liitos = new(); S = new(Y, mikki, Liitos, new Merkkiaanet(), SynchronizationContext.Current!); Pikku = new(S, Y.Asetukset);
        S.MikrofoniEstetty = () => Avaa(Sivu.Asetukset);
        Y.Asetukset.Muuttui += AsetusMuuttui; Y.Sanasto.Muuttui += Ilmoita; Y.Historia.Muuttui += Ilmoita; S.Muuttui += () => { if (Koukku != null) Koukku.Logiikka.Aanittaa = S.Aanittaa; Ilmaisin?.Paivita(); };
    }
    /// <summary>Mallin kirjastot: Microsoftin C++-kirjastot tulevat ohjelman mukana, jotta malli toimii myös koneessa, josta ne puuttuvat.</summary>
    static void ValmisteleMalli()
    {
        if (!Avx2.IsSupported) throw new TunnistusVirhe(VirheLaji.SuoritinEiRiita);
        foreach (var n in new[] { "vcruntime140", "vcruntime140_1", "msvcp140", "vcomp140" }) { var u = Path.Combine(AppContext.BaseDirectory, "vcruntime", n + ".dll"); if (File.Exists(u) && !NativeLibrary.TryLoad(u, out _)) Loki.Kirjaa("kirjasto ei aukea: " + n); }
    }

    public void Kaynnista(bool hiljaa, bool testi = false)
    {
        Koukku = new(S, SynchronizationContext.Current!); PaivitaKaytto();
        if (testi) return;
        Ilmaisin = new(this); Ilmaisin.Paivita(); if (!hiljaa || !Y.Asetukset.T.Kayttoonotettu) Avaa(Sivu.Sanelut);
        Loki.Kirjaa($"käynnistyi, versio {Versio}, Windows {Environment.OSVersion.Version}, koukku {Koukku.Paalla}");
        var t = new DispatcherTimer { Interval = TimeSpan.FromHours(6) }; t.Tick += (_, _) => Huolla(); t.Start(); TarkistaVersio(); _ = PalautaKohta();
    }
    async Task PalautaKohta() { await Task.Delay(2000); await S.PalautaKeskeytyneet(); Y.Historia.Siivoa(Y.Asetukset.T.AanetPaivia); }
    void Huolla() { Y.Historia.Siivoa(Y.Asetukset.T.AanetPaivia); TarkistaVersio(); }
    public async void TarkistaVersio()
    {
        if (!Y.Asetukset.T.Paivitykset) { UusiVersio = null; versioKatsottu = DateTime.MinValue; Ilmoita(); return; }
        if (DateTime.UtcNow - versioKatsottu < TimeSpan.FromHours(23)) return;
        versioKatsottu = DateTime.UtcNow; UusiVersio = await Paivitys.Uusi(typeof(Sovellus).Assembly.GetName().Version!); Ilmoita();
    }

    public bool AvainOn => Y.Avain.Lue() != null;
    public IMikrofoni UusiMikrofoni() => mikki();
    public void Ilmoita() => TiedotMuuttuivat?.Invoke();
    void AsetusMuuttui()
    {
        var ennen = Tekstit.Nyt.Suomi; Tekstit.Valitse(Y.Asetukset.T.Kayttoliittyma); PaivitaKaytto(); Ilmaisin?.Paivita();
        if (Tekstit.Nyt.Suomi != ennen) Dispatcher.BeginInvoke(() => { if (Paaikkuna is { IsVisible: true } p) p.Rakenna(); }); else Ilmoita();
    }
    /// <summary>Käyttöönoton viimeisessä vaiheessa sanelua saa jo kokeilla. Muuten näppäimiin ei kosketa ennen käyttöönottoa.</summary>
    void PaivitaKaytto()
    {
        S.Kaytossa = Y.Asetukset.T.Kayttoonotettu || kokeilu;
        if (Koukku != null) { Koukku.Logiikka.Pito = S.Kaytossa ? Y.Asetukset.T.Pitonappain : Nappaimet.Ei; Koukku.Logiikka.Pika = S.Kaytossa ? Y.Asetukset.T.Pikanappain : null; }
        if (!Kuvataan) Pikku.Paivita();
    }
    public void Kokeilu(bool k) { if (kokeilu == k) return; kokeilu = k; PaivitaKaytto(); }
    public void OtaKayttoon()
    {
        if (!Kuvataan) Asennus.Kirjautuessa = true;
        kokeilu = false; Y.Asetukset.Muuta(t => t.Kayttoonotettu = true); Paaikkuna?.Nayta(Sivu.Sanelut);
    }
    public void Avaa(Sivu s) { Paaikkuna ??= new(); Paaikkuna.Nayta(s); }
    /// <summary>Valikko vei kohdistuksen, joten palataan ensin siihen ohjelmaan, johon käyttäjä kirjoitti.</summary>
    public async void VaihdaValikosta() { if (!S.Aanittaa && Natiivi.ViimeisinKohde != 0) Natiivi.SetForegroundWindow(Natiivi.ViimeisinKohde); await Task.Delay(200); S.Vaihda(); }
    public void KysyPoisto(bool toinenKaynnissa)
    {
        var K = Tekstit.Nyt; var (ok, tiedot) = Kysymys.Kysy(K["poistaVarmistus"], null, K["poista"], K["poistaTiedot"], Paaikkuna); if (!ok) return;
        Sulje(); if (toinenKaynnissa) Asennus.SuljeKaynnissaOleva(); Asennus.Poista(tiedot); Shutdown();
    }
    void Sulje() { if (S.Aanittaa) S.Peru(); Koukku?.Dispose(); Koukku = null; Ilmaisin?.Dispose(); Ilmaisin = null; Malli.Keskeyta(); paikallinen.Dispose(); if (Paaikkuna != null) { Paaikkuna.SaaSulkea = true; Paaikkuna.Close(); } Pikku.Close(); }
    public void Lopeta() { Sulje(); Shutdown(); }
}
