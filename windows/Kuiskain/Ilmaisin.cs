using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using Bitmap = System.Drawing.Bitmap;
using Graphics = System.Drawing.Graphics;
using Icon = System.Drawing.Icon;
using WF = System.Windows.Forms;

namespace Kuiskain;

/// <summary>Kuvake ilmaisinalueella. Napsautus avaa ikkunan, oikea nappi valikon.</summary>
sealed class Ilmaisin : IDisposable
{
    readonly WF.NotifyIcon k; readonly Icon tavallinen, aanittaa; readonly Sovellus app;
    readonly HwndSource apu = new(new HwndSourceParameters("Kuiskaimen valikko") { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 });
    public Ilmaisin(Sovellus app)
    {
        this.app = app; using var v = typeof(Ilmaisin).Assembly.GetManifestResourceStream("Kuiskain.ico")!; tavallinen = new Icon(v, WF.SystemInformation.SmallIconSize); aanittaa = Pisteella(tavallinen);
        k = new WF.NotifyIcon { Icon = tavallinen, Text = "Kuiskain", Visible = true };
        k.MouseUp += (_, e) => { if (e.Button == WF.MouseButtons.Left) app.Avaa(Sivu.Sanelut); else if (e.Button == WF.MouseButtons.Right) Avaa(); };
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(nint k);
    static Icon Pisteella(Icon i)
    {
        using var b = new Bitmap(i.Width, i.Height); using (var g = Graphics.FromImage(b)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.DrawIcon(i, new System.Drawing.Rectangle(0, 0, b.Width, b.Height)); var d = b.Width * 0.55f; g.FillEllipse(System.Drawing.Brushes.Red, b.Width - d, b.Height - d, d - 0.5f, d - 0.5f); }
        var h = b.GetHicon(); using var x = Icon.FromHandle(h); var u = (Icon)x.Clone(); DestroyIcon(h); return u;
    }
    public void Paivita()
    {
        var uusi = app.S.Aanittaa ? aanittaa : tavallinen; if (k.Icon != uusi) k.Icon = uusi;
        var t = "Kuiskain: " + Tekstit.Nyt.Ohje(app.Y.Asetukset.T); k.Text = t.Length > 120 ? t[..120] : t;
    }
    public ContextMenu Valikko()
    {
        var K = Tekstit.Nyt; var m = new ContextMenu();
        void L(string n, Action? a) { var i = new MenuItem { Header = new TextBlock { Text = n }, IsEnabled = a != null }; if (a != null) i.Click += (_, _) => a(); m.Items.Add(i); }
        if (!app.Y.Asetukset.T.Kayttoonotettu) L(K["viimeistele"], () => app.Avaa(Sivu.Sanelut));
        else { L(app.S.Aanittaa ? K["lopetaSanelu"] : K["aloitaSanelu"], app.VaihdaValikosta); L(K.Ohje(app.Y.Asetukset.T), null); }
        if (app.UusiVersio is { } v) L(K.M("uusiVersio", v), () => Ui.Avaa(Paivitys.Sivu));
        m.Items.Add(new Separator());
        if (app.Y.Historia.Uusin is { } u) L(K.M("kopioiEdellinen", u.Teksti.Length > 34 ? u.Teksti[..34] + "…" : u.Teksti), () => _ = app.Liitos.Kopioi(u.Teksti));
        L(K["valikkoSanelut"], () => app.Avaa(Sivu.Sanelut)); L(K["valikkoSanasto"], () => app.Avaa(Sivu.Sanasto)); L(K["valikkoAsetukset"], () => app.Avaa(Sivu.Asetukset)); L(K["valikkoOhje"], () => Ui.Avaa(Paivitys.Ohjeet + K["ohjeTiedosto"]));
        m.Items.Add(new Separator()); L(K["lopeta"], app.Lopeta); return m;
    }
    void Avaa()
    {
        var m = Valikko(); m.Placement = PlacementMode.MousePoint;
        Natiivi.SetForegroundWindow(apu.Handle);        // ilman tätä valikko ei sulkeudu, kun napsautetaan muualle
        m.IsOpen = true; if (PresentationSource.FromVisual(m) is HwndSource h) Natiivi.SetForegroundWindow(h.Handle);
    }
    public void Dispose() { k.Visible = false; k.Dispose(); apu.Dispose(); }
}
