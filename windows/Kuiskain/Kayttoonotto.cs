namespace Kuiskain;

/// <summary>Kolme vaihetta: mikrofoni, tunnistustapa ja kokeilu. Seuraavaan pääsee vasta, kun edellinen on kunnossa.</summary>
sealed class Kayttoonotto : Nakyma
{
    int vaihe = 1; readonly TextBlock otsikko = Ui.Teksti("", 24, true), selite = Ui.Teksti("", vari: Ui.Teksti2); readonly Border[] pisteet = [.. Enumerable.Range(0, 3).Select(_ => new Border { Height = 8, CornerRadius = new(4), VerticalAlignment = VerticalAlignment.Center })];
    readonly ContentControl sisus = new() { Focusable = false }; readonly Button takaisin, jatka; Mikkikokeilu? mikki; TextBox? kokeilukentta;
    public Kayttoonotto()
    {
        takaisin = Ui.Nappi(K["takaisin"], () => Siirry(vaihe - 1)); jatka = Ui.Nappi("", () => { if (vaihe == 3) App.OtaKayttoon(); else Siirry(vaihe + 1); }, true); jatka.MinWidth = 110;
        var kuva = new Image { Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Kuiskain;component/Resurssit/Kuiskain.png")), Width = 52, Height = 52 }; RenderOptions.SetBitmapScalingMode(kuva, BitmapScalingMode.HighQuality);
        var o = Ui.Pino(otsikko, selite.Vali(y: 2)).Vali(16, 0, 16); o.VerticalAlignment = VerticalAlignment.Center;
        var yla = new DockPanel(); DockPanel.SetDock(kuva, Dock.Left); yla.Children.Add(kuva); var p = Ui.Rivissa(6, pisteet); DockPanel.SetDock(p, Dock.Right); yla.Children.Add(p); yla.Children.Add(o);
        var ala = Ui.Laidat(takaisin, jatka); takaisin.HorizontalAlignment = HorizontalAlignment.Left;
        var g = new DockPanel { Margin = new(32, 26, 32, 26) }; DockPanel.SetDock(yla, Dock.Top); DockPanel.SetDock(ala, Dock.Bottom); g.Children.Add(yla); g.Children.Add(ala.Vali(y: 16)); g.Children.Add(new ScrollViewer { Content = sisus, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Padding = new(0, 0, 12, 0) }.Vali(y: 22));
        Content = g; Siirry(1);
    }
    public void Siirry(int n)
    {
        vaihe = n; mikki?.Lopeta(); mikki = null; App.Kokeilu(n == 3); jatka.IsDefault = n < 3;
        (otsikko.Text, selite.Text) = n switch { 1 => (K["tervetuloa"], K["tervetuloaSelite"]), 2 => (K["vTunnistus"], K["vTunnistusSelite"]), _ => (K["vKokeilu"], K.Ohje(A)) };
        for (var i = 0; i < 3; i++) { pisteet[i].Width = i + 1 == n ? 22 : 8; pisteet[i].SetResourceReference(Border.BackgroundProperty, i < n ? Ui.Korostus : "ControlStrongFillColorDisabledBrush"); }
        takaisin.Visibility = n > 1 ? Visibility.Visible : Visibility.Hidden; jatka.Content = n == 3 ? K["valmisNappi"] : K["jatka"];
        switch (n)
        {
            case 1: sisus.Content = mikki = new Mikkikokeilu(Paivita); break;
            case 2: sisus.Content = new TunnistusValinta(); break;
            default:
                kokeilukentta = new TextBox { Height = 130, FontSize = 17, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Padding = new(12, 10, 12, 10), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
                var k = Ui.Kentta(kokeilukentta, K["vKokeiluVihje"]); kokeilukentta.VerticalContentAlignment = VerticalAlignment.Top; ((TextBlock)k.Children[1]).VerticalAlignment = VerticalAlignment.Top; ((TextBlock)k.Children[1]).Margin = new(14, 11, 8, 0);
                sisus.Content = Ui.Pino(k.Vali(a: 12), new NappainValinnat(), AsetusSivu.Kielivalinta(), Ui.Selite(K["vJatkossa"]).Vali(2, 10)); var f = kokeilukentta; Dispatcher.BeginInvoke(() => f.Focus(), System.Windows.Threading.DispatcherPriority.Input); break;
        }
        Paivita();
    }
    protected override void Paivita() { if (vaihe == 3) selite.Text = K.Ohje(A); jatka.IsEnabled = vaihe switch { 1 => mikki?.Riittaa == true, 2 => A.OnPilvi ? App.AvainOn : App.Malli.Vaihe == MallinVaihe.Valmis, _ => true }; }
    protected override void Loppui() { mikki?.Lopeta(); App.Kokeilu(false); }
    /// <summary>Vain näkymien kuvaamiseen.</summary>
    public void Kuvaa(double taso, string teksti) { mikki?.Kuvaa(taso); if (kokeilukentta != null) kokeilukentta.Text = teksti; Paivita(); }
}

/// <summary>Näyttää äänen tason, jotta käyttäjä näkee mikrofonin toimivan ennen ensimmäistä sanelua.</summary>
sealed class Mikkikokeilu : Nakyma
{
    readonly ProgressBar palkki = new() { Maximum = 1, Height = 6 }; readonly StackPanel tila = new(); readonly Action muuttui; IMikrofoni? m; bool esto, kuvataan; double huippu, taso;
    public bool Kuuluu { get; private set; }
    /// <summary>Hiljainenkin mikrofoni riittää jatkamiseen. Vain täysi hiljaisuus kertoo estosta.</summary>
    public bool Riittaa => Kuuluu || huippu > 0.0005;
    bool puuttuu, odottaa;
    public Mikkikokeilu(Action muuttui)
    {
        this.muuttui = muuttui; palkki.Nimi(K["mikrofoni"]);
        Content = Ui.Pino(Ui.Kortti(Ui.Pino(Ui.Rivissa(10, Ui.Kuvake("\uE720", 20, Ui.Korostus), Ui.Teksti(K["vMikki"], 15, true)), Ui.Teksti(K["vMikkiSelite"], vari: Ui.Teksti2).Vali(y: 6, a: 16), palkki, tila.Vali(y: 16)), 20), AsetusSivu.Mikrofonivalinta(() => { Lopeta(); Kaynnista(); }));
    }
    protected override void Alkoi() => Kaynnista();
    protected override void Loppui() => Lopeta();
    void Kaynnista()
    {
        if (App.Kuvataan) return;
        esto = puuttuu = false; huippu = 0; Nayta(); var x = m = App.UusiMikrofoni();
        x.Aloita(false, () => { }, d => { var r = Aani.Rms(d); Dispatcher.BeginInvoke(() => { if (m != x) return; taso = Math.Max(Math.Min(1, Math.Sqrt(r) * 2.4), taso * 0.9); palkki.Value = taso; var ennen = Riittaa; huippu = Math.Max(huippu, r); if (Riittaa != ennen) muuttui(); if (!Kuuluu && huippu > 0.004) { Kuuluu = true; Nayta(); muuttui(); } }); }, _ => Dispatcher.BeginInvoke(() => { if (m != x) return; puuttuu = Mikrofoni.Kaikki().Count == 0; esto = true; Kuuluu = false; huippu = 0; Nayta(); muuttui(); if (puuttuu) Odota(); }));
        _ = VaroitaHiljaisesta(x);
    }
    /// <summary>Windows voi antaa pelkkää hiljaisuutta, jos mikrofonin käyttö on estetty tai mykistetty.</summary>
    async Task VaroitaHiljaisesta(IMikrofoni x) { await Task.Delay(6000); if (m == x && !Kuuluu && huippu < 0.0005) { esto = true; Nayta(); } }
    public void Lopeta() { var x = m; m = null; if (x != null) _ = x.Lopeta(); if (!kuvataan) palkki.Value = taso = 0; }
    void Nayta()
    {
        tila.Children.Clear();
        if (Kuuluu) tila.Children.Add(Ui.Tila("\uEC61", K["vMikkiOk"], Ui.Vihrea));
        else if (esto && puuttuu) tila.Children.Add(Ui.Teksti(K["vMikkiPuuttuu"], 13, vari: Ui.Oranssi));
        else if (esto) { tila.Children.Add(Ui.Teksti(K["vMikkiEsto"], 13, vari: Ui.Oranssi)); var b = Ui.Nappi(K["avaaMikkiasetus"], () => { Ui.Avaa("ms-settings:privacy-microphone"); Odota(); }); b.HorizontalAlignment = HorizontalAlignment.Left; tila.Children.Add(b.Vali(y: 10)); }
    }
    /// <summary>Lupa muuttuu Windowsin asetuksissa, joten mikrofonia kokeillaan uudelleen, kunnes se aukeaa.</summary>
    async void Odota() { if (odottaa) return; odottaa = true; while (IsLoaded && esto) { await Task.Delay(2000); if (IsLoaded && esto) { Lopeta(); Kaynnista(); await Task.Delay(800); } } odottaa = false; }
    public void Kuvaa(double t) { kuvataan = true; if (t < 0) esto = true; else { Kuuluu = true; palkki.Value = t; } Nayta(); }
}
