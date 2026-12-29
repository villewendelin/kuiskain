using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shapes;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace Kuiskain;

/// <summary>Pieni ikkuna, joka on aina päällimmäisenä eikä koskaan vie kohdistusta siltä ohjelmalta, johon kirjoitetaan.
/// Ikkuna itse on aina samankokoinen ja läpinäkyvä: vain sen keskellä oleva pilleri vaihtaa kokoa.</summary>
sealed class Pikkuikkuna : Window
{
    const double Leveys = 620, Korkeus = 56;
    readonly Border pilleri = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, BorderThickness = new(1), BorderBrush = Vari(0x33, 0xFFFFFF) };
    readonly Rectangle[] palkit = [.. Enumerable.Range(0, 26).Select(_ => new Rectangle { Width = 2.5, Height = 3, RadiusX = 1.25, RadiusY = 1.25, Fill = Vari(0xEA, 0xFFFFFF), Margin = new(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Center })];
    readonly DispatcherTimer kello = new() { Interval = TimeSpan.FromMilliseconds(250) }; readonly Sanelija s; readonly Asetukset a; TextBlock? aika; Ellipse? piste; Natiivi.Piste? veto, vetoAlku; bool siirtyi, hiiri; double kx, ky;
    public nint Kahva { get; private set; } public Border Pilleri => pilleri;
    static SolidColorBrush Vari(byte alfa, int rgb) { var b = new SolidColorBrush(Color.FromArgb(alfa, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)); b.Freeze(); return b; }
    static readonly Brush lepo = Vari(0x8C, 0x101010), taysi = Vari(0xE8, 0x181818), punainen = Vari(255, 0xFF453A), oranssi = Vari(255, 0xFF9F0A), vihrea = Vari(255, 0x32D74B), valkoinen = Vari(0xF0, 0xFFFFFF);

    public Pikkuikkuna(Sanelija s, Asetukset a)
    {
        this.s = s; this.a = a; Title = "Kuiskain"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false; ShowActivated = false; Focusable = false; Width = Leveys; Height = Korkeus; WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -10000; ThemeMode = ThemeMode.None;
        Content = pilleri; HaeKeski();
        s.Muuttui += Paivita; s.TasoMuuttui += Tasot; a.Muuttui += Paivita; kello.Tick += (_, _) => Kello();
        pilleri.MouseEnter += (_, _) => { hiiri = true; Varita(); }; pilleri.MouseLeave += (_, _) => { hiiri = false; Varita(); };
        pilleri.MouseLeftButtonDown += (_, e) => { if (!Natiivi.GetCursorPos(out var p)) return; veto = vetoAlku = p; siirtyi = false; pilleri.CaptureMouse(); e.Handled = true; };
        pilleri.MouseMove += (_, _) =>
        {
            if (veto is not { } v || !Natiivi.GetCursorPos(out var p)) return;
            if (!siirtyi && Math.Abs(p.X - vetoAlku!.Value.X) + Math.Abs(p.Y - vetoAlku.Value.Y) < 6) return;
            siirtyi = true; kx += p.X - v.X; ky += p.Y - v.Y; veto = p; Sijoita();
        };
        pilleri.MouseLeftButtonUp += (_, _) =>
        {
            if (veto == null) return; veto = null; pilleri.ReleaseMouseCapture();
            if (siirtyi) a.Muuta(t => { t.IkkunaX = kx; t.IkkunaY = ky; }); else if (s.Tila.Laji == TilaLaji.Valmis) s.Vaihda();
        };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += Naytot; DpiChanged += (_, _) => Dispatcher.BeginInvoke(Sijoita);
    }
    void Naytot(object? o, EventArgs e) => Dispatcher.BeginInvoke(() => { HaeKeski(); Sijoita(); });
    protected override void OnClosed(EventArgs e) { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= Naytot; base.OnClosed(e); }
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e); Kahva = new WindowInteropHelper(this).Handle; Natiivi.EiFokusta(Kahva);
        HwndSource.FromHwnd(Kahva)!.AddHook((nint h, int viesti, nint w, nint l, ref bool hoidettu) => { if (viesti == 0x21 /* WM_MOUSEACTIVATE */) { hoidettu = true; return 3; } return 0; });
    }

    // ---- paikka (oikeina kuvapisteinä, koska näytöillä voi olla eri skaalaus)
    void HaeKeski()
    {
        var t = a.T;
        if (t.IkkunaX is { } x && t.IkkunaY is { } y && Screen.AllScreens.Any(n => n.Bounds.Contains((int)x, (int)y))) { kx = x; ky = y; return; }
        if (Screen.PrimaryScreen is { } p) { kx = p.WorkingArea.Left + p.WorkingArea.Width / 2.0; ky = p.WorkingArea.Bottom - 34 * Natiivi.Skaala(p.WorkingArea.Left + p.WorkingArea.Width / 2, p.WorkingArea.Top + p.WorkingArea.Height / 2); }
    }
    void Sijoita()
    {
        if (Kahva == 0) return;
        var skaala = Natiivi.Skaala((int)kx, (int)ky); pilleri.UpdateLayout(); var puolet = pilleri.ActualWidth * skaala / 2 + 6; var r = Screen.FromPoint(new((int)kx, (int)ky)).WorkingArea;
        var x = puolet * 2 >= r.Width ? r.Left + r.Width / 2.0 : Math.Clamp(kx, r.Left + puolet, r.Right - puolet); double l = Leveys * skaala, k = Korkeus * skaala;
        Natiivi.SetWindowPos(Kahva, -1, (int)(x - l / 2), (int)(ky - k / 2), (int)l, (int)k, 0x0010 /* ei aktivoida */);
    }

    // ---- sisältö
    void Varita() => pilleri.Background = s.Tila.Laji == TilaLaji.Valmis && !hiiri ? lepo : taysi;
    static TextBlock Kuvake(string m, double koko, Brush v) => new() { Text = m, FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = koko, Foreground = v, VerticalAlignment = VerticalAlignment.Center };
    static TextBlock Teksti(string t) => new() { Text = t, FontFamily = new("Segoe UI Variable Text, Segoe UI"), FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = valkoinen, VerticalAlignment = VerticalAlignment.Center };
    static Border Nappi(string m, Brush v, string vihje, Action a)
    {
        var b = new Border { Child = Kuvake(m, 17, v), Background = Brushes.Transparent, Padding = new(4, 6, 4, 6), Cursor = Cursors.Hand, ToolTip = vihje }.Nimi(vihje);
        b.MouseLeftButtonDown += (_, e) => e.Handled = true; b.MouseLeftButtonUp += (_, e) => { e.Handled = true; a(); }; return b;
    }
    public void Paivita()
    {
        var K = Tekstit.Nyt; var t = s.Tila; aika = null; piste = null; kello.IsEnabled = t.Laji == TilaLaji.Aanittaa; pilleri.ToolTip = t.Laji == TilaLaji.Valmis ? "Kuiskain: " + K.Ohje(a.T) : null; pilleri.Cursor = t.Laji == TilaLaji.Valmis ? Cursors.Hand : null;
        double korkeus = 38; var sisus = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var p in palkit) (p.Parent as Panel)?.Children.Remove(p);
        switch (t.Laji)
        {
            case TilaLaji.Valmis: korkeus = 22; sisus.Children.Add(Kuvake("\uE720", 11, valkoinen).Vali(17, 0, 17)); break;
            case TilaLaji.Aanittaa:
                piste = new Ellipse { Width = 9, Height = 9, VerticalAlignment = VerticalAlignment.Center }.Vali(15, 0, 9); sisus.Children.Add(piste); foreach (var p in palkit) sisus.Children.Add(p);
                aika = Teksti("0:00").Vali(10, 0, 15); aika.MinWidth = 26; sisus.Children.Add(aika);
                if (s.Kasivapaa) { aika.Margin = new(10, 0, 6, 0); sisus.Children.Add(Nappi("\uEB90", Vari(0xA6, 0xFFFFFF), K["peruVihje"], s.Peru)); sisus.Children.Add(Nappi("\uEC61", vihrea, K["valmisNappi"], () => s.Lopeta()).Vali(o: 9)); }
                break;
            case TilaLaji.Kasittelee: for (var i = 0; i < 3; i++) { var e = new Ellipse { Width = 6, Height = 6, Fill = valkoinen, Margin = new(i == 0 ? 20 : 3, 0, i == 2 ? 20 : 3, 0) }; e.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0.25, 1, TimeSpan.FromSeconds(0.45)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(i * 0.15) }); sisus.Children.Add(e); } break;
            default: korkeus = 34; sisus.Children.Add(Kuvake(t.Ok ? "\uEC61" : "\uE7BA", 15, t.Ok ? vihrea : oranssi).Vali(14, 0, 8)); sisus.Children.Add(Teksti(t.Viesti).Vali(o: 16)); break;
        }
        pilleri.Child = sisus; pilleri.Height = korkeus; pilleri.CornerRadius = new(korkeus / 2); Varita(); if (t.Laji == TilaLaji.Aanittaa) { Tasot(); Kello(); }
        var nakyy = t.Laji != TilaLaji.Valmis || (a.T.PikkuikkunaAina && s.Kaytossa);
        if (nakyy && !IsVisible) Show(); else if (!nakyy && IsVisible) Hide();
        if (nakyy) Sijoita();
    }
    void Kello() { if (aika != null) aika.Text = Ui.Aika((DateTime.UtcNow - s.AanitysAlkoi).TotalSeconds); if (piste != null) piste.Fill = s.Varalla ? oranssi : punainen; }
    void Tasot() { if (s.Tila.Laji != TilaLaji.Aanittaa) return; for (var i = 0; i < palkit.Length; i++) palkit[i].Height = Math.Clamp(Math.Sqrt(s.Tasot[i]) * 62, 3, 24); }
}
