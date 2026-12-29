using System.Windows.Input;

namespace Kuiskain;

/// <summary>Pitonäppäin ja pikanäppäin. Uusi valinta toimii heti.</summary>
sealed class NappainValinnat : Nakyma
{
    readonly TextBlock huomio = Ui.Selite(""); readonly Button pika; readonly Button poista; readonly TextBlock vihje; bool kuuntelee; Window? ikkuna;
    public NappainValinnat()
    {
        var pito = Ui.Valikko(Nappaimet.Pitovalinnat.Select(v => (v, K.Pitonimi(v))), A.Pitonappain, v => Muuta(a => a.Pitonappain = v));
        pika = Ui.Nappi("", () => { if (kuuntelee) Lopeta(); else Kuuntele(); }).Nimi(K["pika"]); pika.MinWidth = 170;
        poista = Ui.Kuvakenappi("\uE711", K["poistaPika"], () => Muuta(a => a.Pikanappain = null)); vihje = Ui.Selite(K["pikaVihje"]).Vali(y: 4); vihje.TextAlignment = TextAlignment.Right; vihje.MaxWidth = 260;
        var r = Ui.Rivissa(4, poista, pika); r.HorizontalAlignment = HorizontalAlignment.Right;
        var pitorivi = Ui.Rivi(K["pitonappain"], null, pito); ((StackPanel)((Grid)pitorivi.Child).Children[0]).Children.Add(huomio.Vali(y: 2));
        Content = Ui.Pino(pitorivi, Ui.Rivi(K["pika"], null, Ui.Pino(r, vihje).Nimi(K["pika"])));
    }
    protected override void Paivita()
    {
        huomio.Text = A.Pitonappain switch { Nappaimet.OikeaAlt => K["pitoAlt"], Nappaimet.OikeaShift => K["pitoShift"], var v when Nappaimet.Niellaan(v) => K["pitoNiellaan"], _ => "" }; huomio.Nakyy(huomio.Text.Length > 0);
        pika.Content = kuuntelee ? K["pikaPaina"] : A.Pikanappain?.ToString().Replace("␣", K.Suomi ? "Välilyönti" : "Space") ?? K["valitse"]; poista.Nakyy(A.Pikanappain != null && !kuuntelee); vihje.Nakyy(kuuntelee);
    }
    /// <summary>Käynnistyy napista, myös itsetestissä.</summary>
    public void Kuuntele()
    {
        if (App.Koukku is not { } n) return; ikkuna = Window.GetWindow(this); if (ikkuna != null) ikkuna.Deactivated += Pois;
        kuuntelee = true; Paivita();
        n.Logiikka.Tallenna(y => Dispatcher.BeginInvoke(() => { Irti(); if (!kuuntelee) return; kuuntelee = false; if (y != null) Muuta(a => a.Pikanappain = y); else Paivita(); }));
    }
    /// <summary>Toiseen ikkunaan siirtyminen peruu valinnan, jotta näppäimet toimivat siellä normaalisti.</summary>
    void Pois(object? o, EventArgs e) => Lopeta();
    void Irti() { if (ikkuna != null) ikkuna.Deactivated -= Pois; ikkuna = null; }
    void Lopeta() { Irti(); if (!kuuntelee) return; kuuntelee = false; App.Koukku?.Logiikka.Tallenna(null); Paivita(); }
    protected override void Loppui() => Lopeta();
    protected override void OnIsKeyboardFocusWithinChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusWithinChanged(e); if (e.NewValue is false) Lopeta(); }
}

/// <summary>Pilvi omalla avaimella tai oma kone ilman avainta. Sama näkymä käyttöönotossa ja asetuksissa.</summary>
sealed class TunnistusValinta : Nakyma
{
    readonly Border pilvi, oma; readonly RadioButton rPilvi, rOma; readonly StackPanel sPilvi, sOma; readonly FrameworkElement avainOn, avainEi; readonly TextBlock viesti = Ui.Teksti("", 13, vari: Ui.Oranssi); readonly PasswordBox kentta = new() { MinWidth = 280 }; readonly Button tallenna; readonly ProgressBar odota = new() { IsIndeterminate = true, Width = 60, VerticalAlignment = VerticalAlignment.Center }; bool testaa;
    public TunnistusValinta()
    {
        tallenna = Ui.Nappi(K["tallenna"], Tallenna, true); var poista = Ui.Nappi(K["poistaAvain"], () => { App.Y.Avain.Poista(); viesti.Text = ""; App.Ilmoita(); });
        avainOn = Ui.Laidat(Ui.Tila("\uEC61", K["avainTallessa"], Ui.Vihrea), poista);
        kentta.Nimi(K["avainVihje"]); kentta.PasswordChanged += (_, _) => Paivita(); kentta.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Tallenna(); } };
        var kentanVihje = Ui.Vihje(K["avainVihje"], 14, out _); kentta.PasswordChanged += (_, _) => kentanVihje.Nakyy(kentta.Password.Length == 0); var kehys = new Grid(); kehys.Children.Add(kentta); kehys.Children.Add(kentanVihje);
        var avaa = Ui.Nappi(K["teeAvain"], () => Ui.Avaa("https://elevenlabs.io/app/settings/api-keys")); avaa.HorizontalAlignment = HorizontalAlignment.Left;
        avainEi = Ui.Pino(Ui.Teksti(K["avain1"], 13), Ui.Teksti(K["avain2"], 13).Vali(y: 3), Ui.Teksti(K["avain3"], 13).Vali(y: 3), avaa.Vali(y: 10, a: 10), Ui.Rivissa(8, kehys, tallenna, odota));
        sPilvi = Ui.Pino(avainOn, avainEi, viesti.Vali(y: 8)); sOma = Ui.Pino(new MalliLatausNakyma());
        (pilvi, rPilvi) = Kortti("pilvi", "\uE945", K["tapaPilvi"], K["tapaPilviSelite"], sPilvi); (oma, rOma) = Kortti("paikallinen", "\uE72E", K["tapaOma"], K.M("tapaOmaSelite", K["koko"]), sOma);
        Content = Ui.Pino(pilvi, oma);
    }
    static (Border, RadioButton) Kortti(string tapa, string kuvake, string otsikko, string selite, StackPanel sisalto)
    {
        var o = Ui.Pino(Ui.Rivissa(8, Ui.Kuvake(kuvake, 15), Ui.Teksti(otsikko, 14, true)), Ui.Selite(selite).Vali(y: 3));
        var r = new RadioButton { Content = o, GroupName = "tapa" + Guid.NewGuid(), VerticalContentAlignment = VerticalAlignment.Top, HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new(10, 0, 0, 0) }.Nimi(otsikko);
        r.Checked += (_, _) => { if (A.Tapa != tapa) Muuta(a => a.Tapa = tapa); };
        return (Ui.Kortti(Ui.Pino(r, sisalto.Vali(32, 12))), r);
    }
    protected override void Paivita()
    {
        var p = A.OnPilvi; rPilvi.IsChecked = p; rOma.IsChecked = !p; sPilvi.Nakyy(p); sOma.Nakyy(!p);
        pilvi.SetResourceReference(Border.BorderBrushProperty, p ? Ui.Korostus : Ui.Reuna); oma.SetResourceReference(Border.BorderBrushProperty, !p ? Ui.Korostus : Ui.Reuna);
        var on = App.AvainOn; avainOn.Nakyy(on); avainEi.Nakyy(!on); viesti.Nakyy(viesti.Text.Length > 0); tallenna.IsEnabled = kentta.Password.Length > 0 && !testaa; odota.Nakyy(testaa);
    }
    /// <summary>Avain tallennetaan vasta, kun ElevenLabs on hyväksynyt sen.</summary>
    async void Tallenna()
    {
        if (testaa) return;
        if (AvainMuoto.Siisti(kentta.Password) is not { } a) { viesti.Text = K["avainMuoto"]; Paivita(); return; }
        testaa = true; viesti.Text = ""; Paivita(); var v = await PilviYhteys.TestaaAvain(a); testaa = false;
        if (v is { } x) viesti.Text = K.Virhe(x) + ". " + (x == VirheLaji.AvainEiKelpaa ? K["avainLupa"] : "");
        else if (App.Y.Avain.Tallenna(a)) { kentta.Clear(); App.Ilmoita(); return; }
        else viesti.Text = K["levyVirhe"];
        Paivita();
    }
}

sealed class MalliLatausNakyma : Nakyma
{
    MallinVaihe? nayt; ProgressBar? palkki; TextBlock? luku;
    protected override void Paivita()
    {
        var m = App.Malli;
        if (nayt == m.Vaihe && m.Vaihe == MallinVaihe.Lataa) { palkki!.Value = m.Osuus; luku!.Text = $"{m.Osuus * 100:0} %"; return; }
        nayt = m.Vaihe;
        switch (m.Vaihe)
        {
            case MallinVaihe.Ei: var b = Ui.Nappi($"{K["lataaMalli"]} ({K["koko"]})", m.Aloita); b.HorizontalAlignment = HorizontalAlignment.Left; Content = b; break;
            case MallinVaihe.Lataa:
                palkki = new ProgressBar { Maximum = 1, Value = m.Osuus, VerticalAlignment = VerticalAlignment.Center }.Nimi(K["lataaMalli"]); luku = Ui.Teksti($"{m.Osuus * 100:0} %"); luku.Width = 52; luku.TextAlignment = TextAlignment.Right;
                Content = Ui.Laidat(palkki, Ui.Rivissa(10, luku, Ui.Nappi(K["keskeyta"], m.Keskeyta))); break;
            case MallinVaihe.Tarkistaa: Content = Ui.Laidat(new ProgressBar { IsIndeterminate = true, VerticalAlignment = VerticalAlignment.Center }, Ui.Teksti(K["tarkistetaan"]).Vali(12)); break;
            case MallinVaihe.Valmis: Content = Ui.Laidat(Ui.Tila("\uEC61", K["malliOk"], Ui.Vihrea), Ui.Nappi(K["poistaMalli"], m.Poista)); break;
            default: Content = Ui.Laidat(Ui.Teksti(m.Viesti, 13, vari: Ui.Oranssi), Ui.Nappi(K["jatkaLatausta"], m.Aloita).Vali(12)); break;
        }
    }
}
