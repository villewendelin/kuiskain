using System.ComponentModel;

namespace Kuiskain;

enum Sivu { Sanelut, Sanasto, Asetukset }

/// <summary>Pääikkuna. Sulkeminen vain piilottaa sen, ja Kuiskain jää ilmaisinalueelle.</summary>
sealed class Paaikkuna : Window
{
    readonly Border juuri = new(); readonly ContentControl sisus = new() { Focusable = false }; Sivu sivu; bool kayttoonotto;
    public bool SaaSulkea; public UIElement? Nayttamo => sisus.Content as UIElement;
    public Paaikkuna()
    {
        Title = "Kuiskain"; Width = 920; Height = 680; MinWidth = 760; MinHeight = 560; WindowStartupLocation = WindowStartupLocation.CenterScreen; Content = juuri.Vari(Border.BackgroundProperty, Ui.Tausta); Rakenna();
    }
    public void Nayta(Sivu s) { sivu = s; if (!(kayttoonotto && IsVisible && !Sovellus.Nyt.Y.Asetukset.T.Kayttoonotettu)) Rakenna(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Show(); Activate(); }
    public void Rakenna()
    {
        var K = Tekstit.Nyt; kayttoonotto = !Sovellus.Nyt.Y.Asetukset.T.Kayttoonotettu; sisus.Content = null; juuri.Child = null; (sisus.Parent as Panel)?.Children.Remove(sisus);
        if (kayttoonotto) { sisus.Content = new Kayttoonotto(); juuri.Child = sisus; return; }
        var v = new StackPanel { Width = 190, Margin = new(10, 18, 10, 10) };
        foreach (var (s, kuvake, avain) in new[] { (Sivu.Sanelut, "\uE81C", K["sanelut"]), (Sivu.Sanasto, "\uE82D", K["sanasto"]), (Sivu.Asetukset, "\uE713", K["asetukset"]) })
        {
            var r = new RadioButton { Content = Ui.Rivissa(13, Ui.Kuvake(kuvake), Ui.Teksti(avain)), GroupName = "sivut", IsChecked = s == sivu }.Nimi(avain); r.SetResourceReference(StyleProperty, "Sivukohta");
            r.Checked += (_, _) => Vaihda(s); v.Children.Add(r.Vali(a: 4));
        }
        var g = new DockPanel(); DockPanel.SetDock(v, Dock.Left); g.Children.Add(v); g.Children.Add(sisus); juuri.Child = g; Vaihda(sivu);
    }
    void Vaihda(Sivu s) { sivu = s; sisus.Content = s switch { Sivu.Sanelut => new SanelutSivu(), Sivu.Sanasto => new SanastoSivu(), _ => new AsetusSivu() }; }
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!SaaSulkea) { e.Cancel = true; Hide(); sisus.Content = null; }      // näkymien poisto lopettaa mikrofonin kokeilun ja vapauttaa muistin
        base.OnClosing(e);
    }
}
