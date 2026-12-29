using System.Media;
using System.Windows.Threading;

namespace Kuiskain;

// ---- sanelut
sealed class SanelutSivu : Nakyma
{
    readonly TextBox haku = new(); readonly ItemsControl lista = new() { Padding = new(24, 0, 24, 16) }; readonly StackPanel tyhja; readonly TextBlock tyhjaTeksti = Ui.Teksti("", vari: Ui.Teksti2); List<Merkinta> nayt = [];
    public SanelutSivu()
    {
        lista.SetResourceReference(StyleProperty, "Lista"); lista.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(SaneluRivi)) };
        haku.TextChanged += (_, _) => Paivita(); var k = Ui.Kentta(haku, K["hae"]);
        tyhjaTeksti.TextAlignment = TextAlignment.Center; var kuv = Ui.Kuvake("\uE720", 34, Ui.Teksti2); kuv.HorizontalAlignment = HorizontalAlignment.Center; tyhja = Ui.Pino(kuv, tyhjaTeksti.Vali(y: 12)); tyhja.VerticalAlignment = VerticalAlignment.Center; tyhja.HorizontalAlignment = HorizontalAlignment.Center;
        var g = new Grid(); g.Children.Add(lista); g.Children.Add(tyhja); var d = new DockPanel(); DockPanel.SetDock(k, Dock.Top); d.Children.Add(k.Vali(24, 20, 24, 12)); d.Children.Add(g); Content = d;
    }
    protected override void Paivita()
    {
        var r = App.Y.Historia.Rivit; if (haku.Text.Length > 0) r = [.. r.Where(m => m.Teksti.Contains(haku.Text, StringComparison.CurrentCultureIgnoreCase))];
        if (!r.SequenceEqual(nayt) || lista.ItemsSource == null) { nayt = r; lista.ItemsSource = r; }
        tyhja.Nakyy(r.Count == 0); tyhjaTeksti.Text = haku.Text.Length > 0 ? K["eiOsumia"] : K.Ohje(A);
    }
}

sealed class SaneluRivi : ContentControl
{
    static SoundPlayer? soitin; static string? soi;
    public SaneluRivi() { Focusable = false; HorizontalContentAlignment = HorizontalAlignment.Stretch; DataContextChanged += (_, _) => { if (DataContext is Merkinta m) Content = Tee(m); }; }
    static Border Merkki(string s, string vari) => new() { Child = Ui.Teksti(s, 11.5, vari: vari), Padding = new(7, 1, 7, 2), CornerRadius = new(9), BorderThickness = new(1), VerticalAlignment = VerticalAlignment.Center };
    static UIElement Tee(Merkinta m)
    {
        var K = Tekstit.Nyt; var app = Sovellus.Nyt; var aani = Historia.Aanitiedosto(m.Id);
        var tiedot = Ui.Rivissa(10, Ui.Selite(m.Aika.ToLocalTime().ToString(K.Suomi ? "d.M. 'klo' H.mm" : "d MMM, HH:mm", Ui.Alue)), Ui.Selite(Ui.Aika(Math.Round(m.Kesto))));
        var (n, v) = m.Lahde switch { "paikallinen" => ("mOma", Ui.Oranssi), "peruttu" => ("mPeruttu", Ui.Teksti2), "hiljainen" => ("mHiljainen", Ui.Teksti2), "virhe" => ("mVirhe", Ui.Punainen), _ => ("", "") };
        if (n.Length > 0) { var b = Merkki(K[n], v).Vali(10); b.SetResourceReference(Border.BorderBrushProperty, v); tiedot.Children.Add(b); }
        var napit = new StackPanel { Orientation = Orientation.Horizontal };
        if (m.Teksti.Length > 0)
        {
            var korjaa = Ui.Nappi(K["korjaaSana"], () => new KorjausIkkuna(m) { Owner = app.Paaikkuna }.ShowDialog()); korjaa.FontSize = 12; korjaa.Padding = new(9, 3, 9, 3); napit.Children.Add(korjaa.Vali(o: 4));
            napit.Children.Add(Ui.Kuvakenappi("\uE8C8", K["kopioi"], () => _ = app.Liitos.Kopioi(m.Teksti)));
        }
        if (aani != null)
        {
            if (aani.EndsWith(".wav")) napit.Children.Add(Ui.Kuvakenappi("\uE768", K["kuuntele"], () => Soita(m.Id, aani)));
            napit.Children.Add(Ui.Kuvakenappi("\uE72C", K["uudelleen"], () => _ = app.S.TunnistaUudelleen(m)));
        }
        napit.Children.Add(Ui.Kuvakenappi("\uE74D", K["poista"], () => { Vaiti(); app.Y.Historia.Poista(m.Id); }));
        UIElement teksti;
        if (m.Teksti.Length > 0) { var t = new TextBox { Text = m.Teksti }.Nimi(m.Teksti); t.SetResourceReference(StyleProperty, "ValittavaTeksti"); teksti = t.Vali(y: 4); }
        else teksti = Ui.Teksti(K[aani != null ? "eiTekstia" : "eiTekstiaEikaAanta"], vari: Ui.Teksti2).Vali(y: 4);
        return Ui.Kortti(Ui.Pino(Ui.Laidat(tiedot, napit), teksti));
    }
    static void Vaiti() { soitin?.Stop(); soitin?.Dispose(); soitin = null; }
    static async void Soita(string id, string polku)
    {
        var sama = soitin != null && soi == id; Vaiti(); if (sama) return;
        try { var s = soitin = new SoundPlayer(polku); soi = id; var d = new FileInfo(polku).Length / (double)Aani.TavuaSekunnissa; s.Play(); await Task.Delay(TimeSpan.FromSeconds(d + 0.3)); if (soitin == s) Vaiti(); }
        catch (Exception e) { Loki.Kirjaa("kuuntelu: " + e.GetType().Name); }
    }
}

sealed class KorjausIkkuna : Window
{
    public readonly TextBox Vaarin = new(), Oikein = new();
    public KorjausIkkuna(Merkinta m)
    {
        var K = Tekstit.Nyt; Title = K["korjaaSana"]; Width = 560; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var sanat = new WrapPanel();
        foreach (var s in m.Teksti.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) { var p = s.Trim([.. s.Where(c => char.IsPunctuation(c) || char.IsSymbol(c))]); if (p.Length == 0) continue; var b = Ui.Nappi(s, () => { Vaarin.Text = Vaarin.Text.Length == 0 ? p : Vaarin.Text + " " + p; Oikein.Focus(); }); b.Padding = new(8, 3, 8, 4); sanat.Children.Add(b.Vali(0, 0, 5, 5)); }
        var tallenna = Ui.Nappi(K["tallenna"], () => { var app = Sovellus.Nyt; app.Y.Sanasto.Lisaa(Vaarin.Text, Oikein.Text); app.Y.Sanasto.Lisaa(Oikein.Text); app.Y.Historia.Lisaa(m with { Teksti = Siistija.Korvaa(m.Teksti, app.Y.Sanasto.T.Korvaukset) }); Close(); }, true); tallenna.IsDefault = true;
        void Tarkista() => tallenna.IsEnabled = Vaarin.Text.Trim().Length > 0 && Oikein.Text.Trim().Length > 0 && Vaarin.Text.Trim() != Oikein.Text.Trim(); Vaarin.TextChanged += (_, _) => Tarkista(); Oikein.TextChanged += (_, _) => Tarkista(); Tarkista();
        var peru = Ui.Nappi(K["peru"], Close); peru.IsCancel = true; var tyhjenna = Ui.Nappi(K["tyhjenna"], () => { Vaarin.Clear(); Oikein.Clear(); }); tyhjenna.HorizontalAlignment = HorizontalAlignment.Left;
        var g = new Grid(); foreach (var l in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(1, GridUnitType.Star) }) g.ColumnDefinitions.Add(new() { Width = l });
        var nuoli = Ui.Kuvake("\uE72A", 14, Ui.Teksti2).Vali(10, 0, 10); var a = Ui.Kentta(Vaarin, K["vaarin"]); var o = Ui.Kentta(Oikein, K["oikein"]); Grid.SetColumn(nuoli, 1); Grid.SetColumn(o, 2); g.Children.Add(a); g.Children.Add(nuoli); g.Children.Add(o);
        Content = new Border { Padding = new(24), Child = Ui.Pino(Ui.Teksti(K["korjaaSana"], 20, true), Ui.Teksti(K["korjausOhje"], vari: Ui.Teksti2).Vali(y: 4, a: 14), new ScrollViewer { Content = sanat, MaxHeight = 150, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }, g.Vali(y: 14), Ui.Laidat(tyhjenna, Ui.Rivissa(8, peru, tallenna)).Vali(y: 20)) }.Vari(Border.BackgroundProperty, Ui.Tausta);
    }
}

// ---- sanasto
sealed class SanastoSivu : Nakyma
{
    readonly TextBox uusi = new(), vaarin = new(), oikein = new(); readonly TextBlock maara = Ui.Selite(""); readonly ItemsControl sanat = new(), korvaukset = new(); readonly Button lisaaS, lisaaK;
    public SanastoSivu()
    {
        lisaaS = Ui.Nappi(K["lisaa"], LisaaS); lisaaK = Ui.Nappi(K["lisaa"], LisaaK); foreach (var t in new[] { uusi, vaarin, oikein }) t.TextChanged += (_, _) => Napit();
        foreach (var l in new[] { sanat, korvaukset }) { l.SetResourceReference(StyleProperty, "Lista"); l.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(SanastoRivi)) }; }
        var kr = new Grid(); foreach (var l in new[] { new GridLength(1, GridUnitType.Star), new GridLength(8), new GridLength(1, GridUnitType.Star), GridLength.Auto }) kr.ColumnDefinitions.Add(new() { Width = l });
        var v = Ui.Kentta(vaarin, K["vaarin"], () => oikein.Focus()); var o = Ui.Kentta(oikein, K["oikein"], LisaaK); Grid.SetColumn(o, 2); Grid.SetColumn(lisaaK, 3); kr.Children.Add(v); kr.Children.Add(o); kr.Children.Add(lisaaK.Vali(8));
        var g = new Grid { Margin = new(24, 20, 24, 20) }; foreach (var l in new[] { 5.0, 0, 7 }) g.ColumnDefinitions.Add(new() { Width = l == 0 ? new(20) : new(l, GridUnitType.Star) });
        var a = Palsta(K["nimet"], maara, Ui.Laidat(Ui.Kentta(uusi, K["uusiSana"], LisaaS), lisaaS.Vali(8)), sanat); var b = Palsta(K["korvaukset"], Ui.Selite(K["korvauksetSelite"]), kr, korvaukset); Grid.SetColumn(b, 2); g.Children.Add(a); g.Children.Add(b); Content = g; Napit();
    }
    static DockPanel Palsta(string o, TextBlock s, UIElement kentta, ItemsControl l)
    {
        s.MinHeight = 54; s.VerticalAlignment = VerticalAlignment.Top; var y = Ui.Pino(Ui.Teksti(o, 16, true), s.Vali(y: 4, a: 10), kentta); var d = new DockPanel(); DockPanel.SetDock(y, Dock.Top); d.Children.Add(y); l.VerticalAlignment = VerticalAlignment.Stretch; d.Children.Add(l.Vali(y: 12)); return d;
    }
    void Napit() { lisaaS.IsEnabled = uusi.Text.Trim().Length > 0; lisaaK.IsEnabled = vaarin.Text.Trim().Length > 0 && oikein.Text.Trim().Length > 0; }
    void LisaaS() { if (!lisaaS.IsEnabled) return; App.Y.Sanasto.Lisaa(uusi.Text); uusi.Clear(); uusi.Focus(); }
    void LisaaK() { if (!lisaaK.IsEnabled) return; App.Y.Sanasto.Lisaa(vaarin.Text, oikein.Text); vaarin.Clear(); oikein.Clear(); vaarin.Focus(); }
    protected override void Paivita()
    {
        var s = App.Y.Sanasto; var m = s.Mallille(); maara.Text = K.M("nimetSelite", Sanasto.EnintaanSanoja, m.Count); var k = m.ToHashSet();
        sanat.ItemsSource = s.T.Sanat.Select(x => new SanastoKohta(x, null, k.Contains(x))).ToList(); korvaukset.ItemsSource = s.T.Korvaukset.Select(x => new SanastoKohta(x.Oikein, x, true)).ToList();
    }
}
sealed record SanastoKohta(string Sana, Korvaus? Korvaus, bool Kaytossa);
sealed class SanastoRivi : ContentControl
{
    public SanastoRivi()
    {
        Focusable = false; HorizontalContentAlignment = HorizontalAlignment.Stretch;
        DataContextChanged += (_, _) =>
        {
            if (DataContext is not SanastoKohta k) return;
            var t = Ui.Teksti(k.Sana, vari: k.Kaytossa ? Ui.Teksti1 : "TextFillColorDisabledBrush"); UIElement v = t; if (k.Korvaus is { } x) { var w = new WrapPanel { VerticalAlignment = VerticalAlignment.Center }; w.Children.Add(Ui.Teksti(x.Vaarin, vari: Ui.Teksti2)); w.Children.Add(Ui.Kuvake("\uE72A", 11, Ui.Teksti2).Vali(8, 0, 8)); w.Children.Add(t); v = w; }
            var b = Ui.Kortti(Ui.Laidat(v, Ui.Kuvakenappi("\uE711", $"{Tekstit.Nyt["poista"]}: {k.Sana}", () => { if (k.Korvaus is { } y) Sovellus.Nyt.Y.Sanasto.Poista(y); else Sovellus.Nyt.Y.Sanasto.Poista(k.Sana); })), 12); b.Padding = new(12, 4, 6, 4); Content = b;
        };
    }
}

// ---- asetukset
sealed class AsetusSivu : Nakyma
{
    readonly Action paivita; public readonly StackPanel Sisus;
    public static Border Kielivalinta() => Ui.Rivi(K["kieli"], null, Ui.Valikko(Kielet.Kaikki.Select(k => (k.Tunnus, k.Nimi)).Prepend(("auto", K["kieliAuto"])), A.Kieli, v => Muuta(a => a.Kieli = v)));
    public static Border Mikrofonivalinta(Action? muuttui = null)
    {
        var l = App.Kuvataan ? [] : Mikrofoni.Kaikki(); return Ui.Rivi(K["mikrofoni"], null, Ui.Valikko(l.Select(m => ((string?)m.Id, m.Nimi)).Prepend((null, K["mikkiOletus"])), A.Mikrofoni, v => { Muuta(a => a.Mikrofoni = v); muuttui?.Invoke(); }, 280));
    }
    static Border Kytkinrivi(string nimi, string? selite, bool nyt, Action<AsetusTiedot, bool> m, out CheckBox c) { c = Ui.Kytkin(nyt, v => Muuta(a => m(a, v))); return Ui.Rivi(nimi, selite, c); }
    static TextBlock Otsikko(string s, bool eka = false) => Ui.Teksti(s, 14, true).Vali(2, eka ? 0 : 22, 0, 8);
    public AsetusSivu()
    {
        var nopea = Kytkinrivi(K["nopea"], null, A.NopeaPainallus, (a, v) => a.NopeaPainallus = v, out var cNopea); var vali = Kytkinrivi(K["valilyonti"], null, A.ValilyontiPeraan, (a, v) => a.ValilyontiPeraan = v, out var cVali);
        var tayte = Kytkinrivi(K["tayte"], null, A.SiistiTaytesanat, (a, v) => a.SiistiTaytesanat = v, out _); var numerot = Kytkinrivi(K["numerot"], null, A.NumerotNumeroina, (a, v) => a.NumerotNumeroina = v, out _);
        var varalle = Ui.Kortti(Ui.Pino(Ui.Teksti(K["varalle"]), Ui.Selite(K["varalleSelite"]).Vali(y: 2, a: 10), new MalliLatausNakyma()));
        var kirjautuessa = Ui.Kytkin(!App.Kuvataan && Asennus.Kirjautuessa, v => Asennus.Kirjautuessa = v); if (App.Kuvataan) kirjautuessa.IsChecked = true;
        var uusi = Ui.Nappi("", () => Ui.Avaa(Paivitys.Sivu)); var github = Ui.Nappi("GitHub", () => Ui.Avaa(Paivitys.Sivu));
        var tyhjenna = Ui.Nappi(K["tyhjennaHistoria"], () => { if (Kysymys.Kysy(K["tyhjennaVarmistus"], null, K["poista"], omistaja: App.Paaikkuna).Ok) App.Y.Historia.Tyhjenna(); }); var poista = Ui.Nappi(K["poistaSanelu"] + "…", () => App.KysyPoisto(false));
        Sisus = Ui.Pino(
            Otsikko(K["oNappaimet"], true), new NappainValinnat(), nopea, Ui.Rivi(K["peruSanelu"], null, Ui.Teksti("Esc", vari: Ui.Teksti2)),
            Otsikko(K["oTeksti"]), Kielivalinta(), Kytkinrivi(K["enter"], K["enterSelite"], A.LahetaEnterilla, (a, v) => a.LahetaEnterilla = v, out _), vali, tayte, numerot,
            Otsikko(K["oTunnistus"]), new TunnistusValinta(), varalle,
            Otsikko(K["oAani"]), Mikrofonivalinta(), Kytkinrivi(K["merkkiaanet"], null, A.Aanimerkit, (a, v) => a.Aanimerkit = v, out _),
            Otsikko(K["oSovellus"]), Ui.Rivi(K["kayttoliittyma"], null, Ui.Valikko([("auto", K["kayttoliittymaAuto"]), ("fi", "Suomi"), ("en", "English")], A.Kayttoliittyma, v => Muuta(a => a.Kayttoliittyma = v))),
            Kytkinrivi(K["pikkuikkuna"], null, A.PikkuikkunaAina, (a, v) => a.PikkuikkunaAina = v, out _), Ui.Rivi(K["kirjautuessa"], null, kirjautuessa), Kytkinrivi(K["paivitykset"], null, A.Paivitykset, (a, v) => { a.Paivitykset = v; App.TarkistaVersio(); }, out _),
            Ui.Rivi(K.M("versio", Sovellus.Versio), null, Ui.Pino(uusi, github)),
            Otsikko(K["oTiedot"]), Ui.Rivi(K["aanet"], K["aanetSelite"], Ui.Valikko([(0, K["aanet0"]), (7, K.M("aanetN", 7)), (30, K.M("aanetN", 30)), (90, K.M("aanetN", 90))], A.AanetPaivia, v => { Muuta(a => a.AanetPaivia = v); App.Y.Historia.Siivoa(v); App.Ilmoita(); })),
            Ui.Kortti(Ui.Rivissa(8, tyhjenna, poista)));
        Sisus.Margin = new(24, 20, 24, 24); Sisus.MaxWidth = 860; Content = new ScrollViewer { Content = Sisus, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        paivita = () =>
        {
            cNopea.IsEnabled = A.Pitonappain != Nappaimet.Ei; cVali.IsEnabled = !A.LahetaEnterilla; tayte.Nakyy(A.OnSuomi); numerot.Nakyy(A.OnSuomi); varalle.Nakyy(A.OnPilvi);
            uusi.Content = K.M("lataaVersio", App.UusiVersio ?? ""); uusi.Nakyy(App.UusiVersio != null); github.Nakyy(App.UusiVersio == null);
        };
    }
    protected override void Paivita() => paivita();
}
