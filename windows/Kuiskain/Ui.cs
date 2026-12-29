using System.Windows.Automation;
using System.Windows.Input;

namespace Kuiskain;

/// <summary>Pienet apurit, joilla näkymät rakennetaan samannäköisiksi. Värit tulevat Windowsin teemasta, joten vaalea ja tumma vaihtuvat itsestään.</summary>
static class Ui
{
    public const string Teksti1 = "TextFillColorPrimaryBrush", Teksti2 = "TextFillColorSecondaryBrush", Korostus = "AccentFillColorDefaultBrush", Vihrea = "SystemFillColorSuccessBrush", Oranssi = "SystemFillColorCautionBrush", Punainen = "SystemFillColorCriticalBrush", Tausta = "SolidBackgroundFillColorBaseBrush", Korttivari = "CardBackgroundFillColorDefaultBrush", Reuna = "CardStrokeColorDefaultBrush";

    public static T Vari<T>(this T e, DependencyProperty p, string avain) where T : FrameworkElement { e.SetResourceReference(p, avain); return e; }
    public static T Vali<T>(this T e, double v = 0, double y = 0, double o = 0, double a = 0) where T : FrameworkElement { e.Margin = new(v, y, o, a); return e; }
    public static T Nakyy<T>(this T e, bool n) where T : UIElement { e.Visibility = n ? Visibility.Visible : Visibility.Collapsed; return e; }
    public static T Nimi<T>(this T e, string nimi) where T : DependencyObject { AutomationProperties.SetName(e, nimi); return e; }

    public static TextBlock Teksti(string s, double koko = 14, bool vahva = false, string vari = Teksti1) =>
        new TextBlock { Text = s, FontSize = koko, FontWeight = vahva ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }.Vari(TextBlock.ForegroundProperty, vari);
    public static TextBlock Selite(string s) => Teksti(s, 12.5, vari: Teksti2);
    public static TextBlock Kuvake(string merkki, double koko = 16, string vari = Teksti1)
    {
        var t = Teksti(merkki, koko, vari: vari); t.SetResourceReference(TextBlock.FontFamilyProperty, "Kuvakkeet"); t.TextWrapping = TextWrapping.NoWrap; return t;
    }
    public static Button Nappi(string s, Action a, bool korostettu = false)
    {
        var b = new Button { Content = s, Padding = new(14, 6, 14, 6), VerticalAlignment = VerticalAlignment.Center };
        if (korostettu) b.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        b.Click += (_, _) => a(); return b;
    }
    public static Button Kuvakenappi(string merkki, string vihje, Action a)
    {
        var b = new Button { Content = merkki, ToolTip = vihje, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand }.Nimi(vihje);
        b.SetResourceReference(FrameworkElement.StyleProperty, "Kuvakenappi"); b.Click += (_, _) => a(); return b;
    }
    public static StackPanel Pino(params UIElement[] l) { var s = new StackPanel(); foreach (var e in l) s.Children.Add(e); return s; }
    public static StackPanel Rivissa(double vali, params UIElement[] l)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var e in l) { if (s.Children.Count > 0 && e is FrameworkElement f) f.Margin = new(vali, f.Margin.Top, f.Margin.Right, f.Margin.Bottom); s.Children.Add(e); }
        return s;
    }
    /// <summary>Vasen osa vie kaiken tilan, oikea vain tarvitsemansa.</summary>
    public static Grid Laidat(UIElement vasen, UIElement oikea)
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        Grid.SetColumn(oikea, 1); g.Children.Add(vasen); g.Children.Add(oikea); return g;
    }
    public static Border Kortti(UIElement sisalto, double sisus = 16) =>
        new Border { Child = sisalto, Padding = new(sisus, 12, sisus, 12), CornerRadius = new(6), BorderThickness = new(1), Margin = new(0, 0, 0, 4) }.Vari(Border.BackgroundProperty, Korttivari).Vari(Border.BorderBrushProperty, Reuna);

    /// <summary>Asetusrivi: nimi ja selite vasemmalla, säädin oikealla.</summary>
    public static Border Rivi(string nimi, string? selite, FrameworkElement saadin)
    {
        saadin.VerticalAlignment = VerticalAlignment.Center; saadin.Margin = new(20, 0, 0, 0); if (AutomationProperties.GetName(saadin).Length == 0) saadin.Nimi(nimi);
        var v = Pino(Teksti(nimi)); v.VerticalAlignment = VerticalAlignment.Center; if (selite != null) v.Children.Add(Selite(selite).Vali(y: 2));
        var k = Kortti(Laidat(v, saadin)); k.MinHeight = 56; return k;
    }
    public static CheckBox Kytkin(bool nyt, Action<bool> muuttui)
    {
        var c = new CheckBox { IsChecked = nyt }; c.SetResourceReference(FrameworkElement.StyleProperty, "Kytkin"); c.Click += (_, _) => muuttui(c.IsChecked == true); return c;
    }
    public static ComboBox Valikko<T>(IEnumerable<(T Arvo, string Nimi)> kohdat, T nyt, Action<T> muuttui, double leveys = 210)
    {
        var l = kohdat.ToList(); var c = new ComboBox { Width = leveys, VerticalAlignment = VerticalAlignment.Center };
        foreach (var k in l) c.Items.Add(k.Nimi);
        c.SelectedIndex = Math.Max(0, l.FindIndex(k => EqualityComparer<T>.Default.Equals(k.Arvo, nyt)));
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) muuttui(l[c.SelectedIndex].Arvo); }; return c;
    }
    /// <summary>Tekstikenttä, jossa on harmaa vihje tyhjänä.</summary>
    public static Grid Kentta(TextBox t, string vihje, Action? enter = null)
    {
        t.Nimi(vihje); var g = new Grid(); g.Children.Add(t); g.Children.Add(Vihje(vihje, t.FontSize, out var v)); t.VerticalContentAlignment = VerticalAlignment.Center;
        t.TextChanged += (_, _) => v.Nakyy(t.Text.Length == 0); v.Nakyy(t.Text.Length == 0);
        if (enter != null) t.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; enter(); } };
        return g;
    }
    public static TextBlock Vihje(string s, double koko, out TextBlock v) { v = Teksti(s, koko, vari: "TextFillColorTertiaryBrush").Vali(12, 0, 8); v.IsHitTestVisible = false; v.TextWrapping = TextWrapping.NoWrap; v.TextTrimming = TextTrimming.CharacterEllipsis; return v; }
    public static UIElement Tila(string kuvake, string s, string vari) => Rivissa(8, Kuvake(kuvake, 15, vari), Teksti(s, vari: vari));
    public static void Avaa(string osoite) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(osoite) { UseShellExecute = true })?.Dispose(); } catch (Exception e) { Loki.Kirjaa("osoite ei aukea: " + e.GetType().Name); } }
    public static string Aika(double s) { var n = Math.Max(0, (int)s); return $"{n / 60}:{n % 60:00}"; }
    public static System.Globalization.CultureInfo Alue => System.Globalization.CultureInfo.GetCultureInfo(Tekstit.Nyt.Suomi ? "fi-FI" : "en-GB");
}

/// <summary>Näkymä, joka päivittyy, kun asetukset tai muut tiedot muuttuvat. Kuuntelee vain silloin, kun se on ruudulla.</summary>
abstract class Nakyma : ContentControl
{
    protected static Sovellus App => Sovellus.Nyt; protected static AsetusTiedot A => App.Y.Asetukset.T; protected static Tekstit K => Tekstit.Nyt;
    bool paalla;
    protected Nakyma() { Focusable = false; HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch; Loaded += (_, _) => { if (paalla) return; paalla = true; App.TiedotMuuttuivat += Paivita; Paivita(); Alkoi(); }; Unloaded += (_, _) => { if (!paalla) return; paalla = false; App.TiedotMuuttuivat -= Paivita; Loppui(); }; }
    protected virtual void Paivita() { }
    protected virtual void Alkoi() { }
    protected virtual void Loppui() { }
    protected static void Muuta(Action<AsetusTiedot> m) => App.Y.Asetukset.Muuta(m);
}

/// <summary>Kysymysikkuna samassa ulkoasussa kuin muu sovellus.</summary>
sealed class Kysymys : Window
{
    readonly CheckBox? rasti; bool ok;
    Kysymys(string otsikko, string? teksti, string? rastiteksti, string nappi, bool peru)
    {
        Title = "Kuiskain"; Width = 440; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen; ShowInTaskbar = Owner == null;
        var n = Ui.Nappi(nappi, () => { ok = true; Close(); }, true); n.IsDefault = true; var p = Ui.Nappi(Tekstit.Nyt["peru"], Close); p.IsCancel = true;
        var s = Ui.Pino(Ui.Teksti(otsikko, 18, true)); if (teksti != null) s.Children.Add(Ui.Teksti(teksti, vari: Ui.Teksti2).Vali(y: 8));
        if (rastiteksti != null) { rasti = new CheckBox { Content = new TextBlock { Text = rastiteksti, TextWrapping = TextWrapping.Wrap } }.Vali(y: 14); s.Children.Add(rasti); }
        var r = peru ? Ui.Rivissa(8, p, n) : Ui.Rivissa(8, n); r.HorizontalAlignment = HorizontalAlignment.Right; s.Children.Add(r.Vali(y: 22));
        Content = new Border { Child = s, Padding = new(24) }.Vari(Border.BackgroundProperty, Ui.Tausta);
    }
    public static (bool Ok, bool Rasti) Kysy(string otsikko, string? teksti, string nappi, string? rasti = null, Window? omistaja = null, bool peru = true)
    {
        var k = new Kysymys(otsikko, teksti, rasti, nappi, peru); if (omistaja is { IsVisible: true }) { k.Owner = omistaja; k.WindowStartupLocation = WindowStartupLocation.CenterOwner; k.ShowInTaskbar = false; }
        k.ShowDialog(); return (k.ok, k.rasti?.IsChecked == true);
    }
    /// <summary>Vain näkymien kuvaamiseen.</summary>
    public static Window Kuvattavaksi(string otsikko, string? teksti, string nappi, string? rasti) => new Kysymys(otsikko, teksti, rasti, nappi, true);
}
