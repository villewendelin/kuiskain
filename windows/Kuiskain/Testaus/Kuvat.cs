using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Kuiskain.Testaus;

/// <summary>Kaikki näkymät PNG-kuviksi suomeksi ja englanniksi, vaaleana ja tummana. Käyttää keksittyjä esimerkkejä ja omaa tyhjää kansiota.</summary>
static class Kuvat
{
    static string kohde = ""; static int maara;
    public static int Aja(string kansio)
    {
        kohde = Path.GetFullPath(kansio); Directory.CreateDirectory(kohde); Polut.Aseta(Path.Combine(Path.GetTempPath(), "kuiskain-kuvat-" + Environment.ProcessId));
        var s = new Sovellus { Kuvataan = true }; var koodi = 1;
        s.Startup += async (_, _) => { try { await Kaikki(s); koodi = 0; } catch (Exception e) { File.WriteAllText(Path.Combine(kohde, "virhe.txt"), e.ToString()); } s.Shutdown(koodi); };
        s.Run(); try { Directory.Delete(Polut.Juuri, true); } catch (IOException) { } return koodi;
    }
    static async Task Lepo() { await Task.Delay(180); await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); }
    static void Tallenna(FrameworkElement e, string nimi, string? tausta = Ui.Tausta, double reuna = 0)
    {
        e.UpdateLayout(); double l = e.ActualWidth + reuna * 2, k = e.ActualHeight + reuna * 2; if (l < 1 || k < 1) throw new InvalidOperationException("tyhjä kuva: " + nimi); const double t = 1.5;
        var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(tausta != null ? (Brush)Application.Current.FindResource(tausta) : new SolidColorBrush(Color.FromRgb(0x7A, 0x8C, 0xA0)), null, new(0, 0, l, k)); d.DrawRectangle(new VisualBrush(e) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new(0, 0, e.ActualWidth, e.ActualHeight), Stretch = Stretch.Fill }, null, new(reuna, reuna, e.ActualWidth, e.ActualHeight)); }
        var b = new RenderTargetBitmap((int)(l * t), (int)(k * t), 96 * t, 96 * t, PixelFormats.Pbgra32); b.Render(v); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(Path.Combine(kohde, nimi + ".png")); p.Save(f); maara++;
    }
    static async Task Kaikki(Sovellus s)
    {
        var y = s.Y; var nyt = new DateTimeOffset(DateTime.Today.AddHours(14.5));
        foreach (var kieli in new[] { "fi", "en" })
        {
            var fi = kieli == "fi"; y.Asetukset.Muuta(a => { a.Kayttoliittyma = kieli; a.Kieli = kieli; }); await Lepo();
            foreach (var tumma in new[] { false, true })
            {
                s.ThemeMode = tumma ? ThemeMode.Dark : ThemeMode.Light; string N(string n) => $"{kieli}-{(tumma ? "tumma" : "vaalea")}-{n}"; await Lepo();
                y.Asetukset.Muuta(a => { a.Kayttoonotettu = false; a.Tapa = "pilvi"; }); y.Avain.Poista(); s.Malli.Aseta(MallinVaihe.Ei); y.Historia.Tyhjenna(); foreach (var x in y.Sanasto.T.Sanat.ToList()) y.Sanasto.Poista(x); foreach (var x in y.Sanasto.T.Korvaukset.ToList()) y.Sanasto.Poista(x);
                s.Avaa(Sivu.Sanelut); var i = s.Paaikkuna!; await Lepo(); FrameworkElement J() => (FrameworkElement)i.Content; var o = (Kayttoonotto)i.Nayttamo!;
                o.Kuvaa(0.55, ""); await Lepo(); Tallenna(J(), N("1-mikrofoni")); o.Siirry(1); await Lepo(); o.Kuvaa(-1, ""); await Lepo(); Tallenna(J(), N("1-mikrofoni-estetty"));
                o.Siirry(2); await Lepo(); Tallenna(J(), N("2-avain")); y.Asetukset.Muuta(a => a.Tapa = "paikallinen"); s.Malli.Aseta(MallinVaihe.Lataa, 0.42); await Lepo(); Tallenna(J(), N("2-oma-kone")); s.Malli.Aseta(MallinVaihe.Virhe, 0, Tekstit.Nyt["latausVirhe"]); await Lepo(); Tallenna(J(), N("2-lataus-katkesi"));
                y.Asetukset.Muuta(a => a.Tapa = "pilvi"); y.Avain.Tallenna("esimerkkiavain-0123456789"); o.Siirry(3); await Lepo(); Tallenna(J(), N("3-kokeilu-tyhja")); o.Kuvaa(0, fi ? "Hei, tämä on ensimmäinen saneluni. " : "Hi, this is my first dictation. "); await Lepo(); Tallenna(J(), N("3-kokeilu"));
                s.OtaKayttoon(); await Lepo(); Tallenna(J(), N("sanelut-tyhja"));
                var e = fi ? new[] { ("Hei Laura, voidaanko siirtää huominen palaveri kello 14:ään? Ehdin silloin käydä materiaalit läpi.", "pilvi"), ("Osta kaupasta maitoa, leipää ja 2 kiloa perunoita.", "pilvi"), ("Kirjoitin tämän junassa ilman nettiä.", "paikallinen"), ("", "peruttu"), ("Kiitos tarjouksesta. Palaan asiaan perjantaihin mennessä, kun olemme käyneet luvut läpi tiimin kanssa. Voisitko lähettää vielä erittelyn toimituskuluista ja kertoa, mikä on nopein mahdollinen toimitusaika?", "pilvi"), ("", "virhe") }
                    : new[] { ("Hi Laura, could we move tomorrow's meeting to 2 pm? That gives me time to go through the material.", "pilvi"), ("Buy milk, bread and 2 kilos of potatoes.", "pilvi"), ("I wrote this on the train with no internet.", "paikallinen"), ("", "peruttu"), ("Thanks for the offer. I will get back to you by Friday, once we have gone through the numbers with the team. Could you also send a breakdown of the shipping costs and tell me the fastest possible delivery time?", "pilvi"), ("", "virhe") };
                for (var j = 0; j < e.Length; j++) { var id = "esim" + j; File.WriteAllBytes(Path.Combine(Polut.Aanet, id + ".wav"), Aani.Wav(new byte[3200])); y.Historia.Lisaa(new(id, nyt.AddMinutes(-j * 47), 4 + j * 5, e[j].Item1, "", e[j].Item2, 0.2)); }
                await Lepo(); Tallenna(J(), N("sanelut"));
                foreach (var x in fi ? new[] { "Jyväskylä", "GitHub", "Annukka Virtanen", "ElevenLabs" } : ["GitHub", "Siobhan O'Neill", "ElevenLabs", "Kubernetes"]) y.Sanasto.Lisaa(x);
                y.Sanasto.Lisaa(fi ? "Jyväs kylä" : "git hub", fi ? "Jyväskylä" : "GitHub"); y.Sanasto.Lisaa("Shivon", "Siobhan"); s.Avaa(Sivu.Sanasto); await Lepo(); Tallenna(J(), N("sanasto"));
                s.Avaa(Sivu.Asetukset); await Lepo(); Tallenna(J(), N("asetukset")); Tallenna(((AsetusSivu)i.Nayttamo!).Sisus, N("asetukset-kaikki"));
                y.Asetukset.Muuta(a => { a.Pitonappain = Nappaimet.OikeaAlt; a.Tapa = "paikallinen"; }); s.Malli.Aseta(MallinVaihe.Valmis, 1); s.UusiVersio = "2.1.0"; s.Ilmoita(); await Lepo(); Tallenna(((AsetusSivu)i.Nayttamo!).Sisus, N("asetukset-oma-kone")); y.Asetukset.Muuta(a => { a.Pitonappain = Nappaimet.OikeaCtrl; a.Tapa = "pilvi"; }); s.UusiVersio = null;
                var k = new KorjausIkkuna(y.Historia.Rivit[0]) { Owner = i }; k.Show(); k.Vaarin.Text = "Laura"; k.Oikein.Text = "Lauri"; await Lepo(); Tallenna((FrameworkElement)k.Content, N("korjaus")); k.Close();
                var q = Kysymys.Kuvattavaksi(Tekstit.Nyt["poistaVarmistus"], null, Tekstit.Nyt["poista"], Tekstit.Nyt["poistaTiedot"]); q.Show(); await Lepo(); Tallenna((FrameworkElement)q.Content, N("poisto")); q.Close();
                if (tumma) continue;            // pieni ikkuna on aina tumma
                foreach (var (n, t, kv) in new[] { ("lepo", new Tila(TilaLaji.Valmis), false), ("aanittaa", new(TilaLaji.Aanittaa), false), ("kadet-vapaana", new(TilaLaji.Aanittaa), true), ("kasittelee", new(TilaLaji.Kasittelee), false), ("viesti", new(TilaLaji.Viesti, Tekstit.Nyt["peruttu"]), false), ("pisin-viesti", new(TilaLaji.Viesti, Tekstit.Nyt.Varalla(VirheLaji.KiintioLoppui)), false), ("virhe", new(TilaLaji.Viesti, Tekstit.Nyt.Virhe(VirheLaji.AvainEiKelpaa) + Tekstit.Nyt["aaniTallessa"], false), false) })
                { s.S.Testitila(t, kv); s.Pikku.Paivita(); await Lepo(); Tallenna(s.Pikku.Pilleri, $"{kieli}-pikku-{n}", null, 12); }
                s.S.Testitila(new(TilaLaji.Valmis), false);
            }
        }
        s.Paaikkuna!.Activate(); await Task.Delay(500);         // yksi oikea ruutukaappaus: ikkunan kehys ja pieni ikkuna niin kuin ne näkyvät
        try { var r = System.Windows.Forms.Screen.PrimaryScreen!.Bounds; using var b = new System.Drawing.Bitmap(r.Width, r.Height); using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(r.Location, new(0, 0), r.Size); b.Save(Path.Combine(kohde, "ruutu.png")); } catch (Exception e) { File.WriteAllText(Path.Combine(kohde, "ruutu-ei-onnistunut.txt"), e.Message); }
        File.WriteAllText(Path.Combine(kohde, "maara.txt"), maara.ToString());
    }
}
