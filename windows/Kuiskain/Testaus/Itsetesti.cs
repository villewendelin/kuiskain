using System.Diagnostics;
using System.Text;
using Microsoft.Win32;
using Kuiskain.Testit;
using N = Kuiskain.Ydin.Nappaimet;

namespace Kuiskain.Testaus;

/// <summary>Todistaa oikeassa Windowsissa ilman mikrofonia ja nettiä: koukku, koko kulku, liittäminen toiseen kenttään ja leikepöydän palautus.</summary>
static class Itsetesti
{
    static readonly StringBuilder u = new(); static int ok, vika;
    static void On(bool e, string n) { if (e) ok++; else vika++; u.AppendLine((e ? "ok    " : "VIKA  ") + n); }
    static void Sama<T>(T s, T o, string n) => On(EqualityComparer<T>.Default.Equals(s, o), EqualityComparer<T>.Default.Equals(s, o) ? n : $"{n}: saatiin [{s}], odotettiin [{o}]");
    static int Loppu(string? tiedosto) { u.AppendLine($"{ok} ok, {vika} vikaa"); if (tiedosto != null) File.WriteAllText(tiedosto, u.ToString()); return vika == 0 && ok > 0 ? 0 : 1; }
    static async Task<bool> Odota(Func<bool> e, int ms = 5000) { var a = Stopwatch.StartNew(); while (!e()) { if (a.ElapsedMilliseconds > ms) return false; await Task.Delay(15); } return true; }

    sealed class Tiedostomikki : IMikrofoni
    {
        volatile bool loppu; Task t = Task.CompletedTask;
        public void Aloita(bool oletus, Action alkoi, Action<byte[]> aani, Action<VirheLaji> virhe) => t = Task.Run(async () =>
        {
            var d = Aani.Tavuiksi([.. Enumerable.Range(0, 32000).Select(i => (float)(0.2 * Math.Sin(i * 0.17)))]); alkoi(); var a = Stopwatch.StartNew(); long i = 0;
            while (!loppu) { while (!loppu && i < a.ElapsedMilliseconds * 32) { aani(d[(int)(i % 64000)..(int)(i % 64000 + 320)]); i += 320; } await Task.Delay(5); }
        });
        public async Task Lopeta() { loppu = true; await t; }
    }
    // Merkintä 0: koukku näkee nämä kuin käyttäjän omat painallukset.
    static void Alas(params int[] k) => Natiivi.Laheta(k.Select(x => (x, false)), 0); static void Ylos(params int[] k) => Natiivi.Laheta(k.Select(x => (x, true)), 0);

    public static int Aja(string? tiedosto)
    {
        Polut.Aseta(Path.Combine(Path.GetTempPath(), "kuiskain-itsetesti-" + Environment.ProcessId)); using var pilvi = new Valepalvelin(); PilviYhteys.Osoite = pilvi.Osoite;
        var s = new Sovellus(() => new Tiedostomikki()); s.Startup += async (_, _) => { try { await Kaikki(s, pilvi); } catch (Exception e) { On(false, "kaatui: " + e); } s.Lopeta(); };
        s.Run(); if (vika > 0 && File.Exists(Polut.LokiTiedosto)) u.AppendLine("--- loki").AppendLine(File.ReadAllText(Polut.LokiTiedosto)); try { Directory.Delete(Polut.Juuri, true); } catch (IOException) { }
        return Loppu(tiedosto);
    }
    static async Task Kaikki(Sovellus s, Valepalvelin pilvi)
    {
        const string avain = "testiavain-0123456789-äö"; On(!s.Y.Avain.Tallenna(avain), "avain, jossa on ääkkösiä, ei kelpaa"); On(s.Y.Avain.Tallenna("testiavain-0123456789"), "avain tallentuu (DPAPI)"); Sama(new Avainsailo().Lue(), "testiavain-0123456789", "avain aukeaa uudelleen"); On(!Encoding.Latin1.GetString(File.ReadAllBytes(Polut.Avain)).Contains("testiavain"), "avain ei ole levyllä selväkielisenä");
        s.Y.Asetukset.Muuta(a => { a.Kayttoonotettu = true; a.Kieli = "fi"; a.Kayttoliittyma = "fi"; }); s.Kaynnista(true, testi: true); On(s.Koukku!.Paalla, "näppäinkoukku asentui");
        var kentta = new TextBox { AcceptsReturn = true, FontSize = 16 }; var i = new Window { Title = "Itsetesti", Width = 500, Height = 260, Content = kentta, Topmost = true }; i.Show(); i.Activate(); kentta.Focus(); await Task.Delay(500);
        var kahva = new System.Windows.Interop.WindowInteropHelper(i).Handle; if (Natiivi.GetForegroundWindow() != kahva) { Natiivi.SetForegroundWindow(kahva); await Task.Delay(300); } Sama(Natiivi.GetForegroundWindow(), kahva, "testi-ikkuna on etualalla");
        On(s.Pikku.IsVisible, "pieni ikkuna näkyy"); On((Natiivi.GetWindowLongPtrW(s.Pikku.Kahva, -20) & 0x08000008) == 0x08000008, "pieni ikkuna: päällimmäinen, ei kohdistusta");
        async Task Leike(string t) { Clipboard.SetText(t); await Task.Delay(100); }
        void Tyhjaa() => kentta.Clear();

        // pito
        await Leike("vanha leikepöytä"); Alas(N.OikeaCtrl); On(await Odota(() => s.S.Aanittaa), "oikea Ctrl pohjassa aloittaa"); await Task.Delay(700); Sama(Natiivi.GetForegroundWindow(), kahva, "kohdistus pysyy äänityksen aikana"); Ylos(N.OikeaCtrl);
        On(await Odota(() => kentta.Text.Length > 0), "teksti liittyi kenttään"); Sama(kentta.Text, "Testilause numero 1. ", "liitetty teksti"); await Task.Delay(1900); Sama(Clipboard.GetText(), "vanha leikepöytä", "leikepöytä palautui");
        // kuva leikepöydällä
        Tyhjaa(); var kuva = System.Windows.Media.Imaging.BitmapSource.Create(8, 6, 96, 96, PixelFormats.Bgr32, null, Enumerable.Repeat((byte)0x7F, 8 * 6 * 4).ToArray(), 32); Clipboard.SetImage(kuva); await Task.Delay(150);
        Alas(N.OikeaCtrl); await Task.Delay(600); Ylos(N.OikeaCtrl); On(await Odota(() => kentta.Text.Length > 0), "teksti liittyi, kun leikepöydällä on kuva"); await Task.Delay(1900); On(Clipboard.ContainsImage() && Clipboard.GetImage() is { PixelWidth: 8, PixelHeight: 6 }, "kuva palautui leikepöydälle"); On(!Clipboard.ContainsText(), "sanelun teksti ei jäänyt leikepöydälle");
        // käyttäjä kopioi heti liittämisen jälkeen
        Tyhjaa(); Alas(N.OikeaCtrl); await Task.Delay(600); Ylos(N.OikeaCtrl); await Odota(() => kentta.Text.Length > 0); await Task.Delay(200); Clipboard.SetText("käyttäjän uusi"); await Task.Delay(1900); Sama(Clipboard.GetText(), "käyttäjän uusi", "käyttäjän uutta kopiota ei korvata");
        // nopea painallus
        Tyhjaa(); Alas(N.OikeaCtrl); await Task.Delay(80); Ylos(N.OikeaCtrl); On(await Odota(() => s.S.Kasivapaa), "nopea painallus jättää päälle"); await Task.Delay(500); Alas(N.OikeaCtrl); await Task.Delay(80); Ylos(N.OikeaCtrl); On(await Odota(() => kentta.Text.Length > 0), "toinen painallus liittää"); await Task.Delay(300);
        // pikanäppäin
        Tyhjaa(); async Task Pika() { Alas(N.VasenCtrl, N.VasenAlt, N.Valilyonti); await Task.Delay(60); Ylos(N.Valilyonti, N.VasenAlt, N.VasenCtrl); }
        await Pika(); On(await Odota(() => s.S.Kasivapaa && s.S.Aanittaa), "Ctrl+Alt+välilyönti aloittaa"); await Task.Delay(600); Sama(kentta.Text, "", "pikanäppäimen välilyönti ei mene kenttään"); await Pika(); On(await Odota(() => kentta.Text.Length > 0), "Ctrl+Alt+välilyönti lopettaa ja liittää"); await Task.Delay(300);
        // Esc
        Tyhjaa(); var esc = 0; i.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) esc++; }; await Pika(); await Odota(() => s.S.Aanittaa); await Task.Delay(400); Alas(N.Esc); Ylos(N.Esc); On(await Odota(() => !s.S.Aanittaa), "Esc peruu"); await Task.Delay(700); Sama(kentta.Text, "", "peruttua ei liitetä"); Sama(esc, 0, "Esc ei mene muille äänityksen aikana"); Alas(N.Esc); Ylos(N.Esc); On(await Odota(() => esc == 1), "Esc toimii normaalisti muuten");
        // toinen pikanäppäin samalla Ctrl:llä
        kentta.Text = "valitse minut"; kentta.Focus(); await Task.Delay(100); var ennen = s.Y.Historia.Rivit.Count; Alas(N.OikeaCtrl); await Task.Delay(60); Alas(0x41); await Task.Delay(40); Ylos(0x41); await Task.Delay(40); Ylos(N.OikeaCtrl); await Task.Delay(600); Sama(kentta.SelectedText, "valitse minut", "Ctrl+A toimii pitonäppäimellä"); On(!s.S.Aanittaa && s.Y.Historia.Rivit.Count == ennen, "Ctrl+A ei jätä sanelua");
        // Enter
        Tyhjaa(); s.Y.Asetukset.Muuta(a => a.LahetaEnterilla = true); Alas(N.OikeaCtrl); await Task.Delay(600); Ylos(N.OikeaCtrl); On(await Odota(() => kentta.Text.EndsWith('\n')), "Enter painetaan tekstin jälkeen"); On(kentta.Text.TrimEnd().EndsWith('.') && !kentta.Text.Contains(". \r"), "ei välilyöntiä ennen Enteriä"); s.Y.Asetukset.Muuta(a => a.LahetaEnterilla = false); await Task.Delay(300);
        // Caps Lock ja oikea Alt pitonäppäimenä
        foreach (var (vk, n) in new[] { (N.CapsLock, "Caps Lock"), (N.OikeaAlt, "oikea Alt"), (N.F1 + 8, "F9"), (N.OikeaShift, "oikea Shift") })
        {
            Tyhjaa(); kentta.Focus(); s.Y.Asetukset.Muuta(a => a.Pitonappain = vk); var lukko = System.Windows.Input.Keyboard.IsKeyToggled(System.Windows.Input.Key.CapsLock); Alas(vk); On(await Odota(() => s.S.Aanittaa), n + " aloittaa"); await Task.Delay(600); Ylos(vk); On(await Odota(() => kentta.Text.Length > 0), n + ": teksti liittyi");
            if (vk == N.CapsLock) Sama(System.Windows.Input.Keyboard.IsKeyToggled(System.Windows.Input.Key.CapsLock), lukko, "Caps Lock ei vaihda isoja kirjaimia päälle"); await Task.Delay(300);
        }
        s.Y.Asetukset.Muuta(a => a.Pitonappain = N.OikeaCtrl);
        // pikanäppäimen tallennus painamalla
        Yhdistelma? uusi = null; s.Koukku!.Logiikka.Tallenna(y => uusi = y); Alas(N.VasenCtrl, 0x56); await Task.Delay(60); Ylos(0x56, N.VasenCtrl); await Task.Delay(100); On(uusi == null && s.Koukku.Logiikka.Tallentaa, "Ctrl+V ei kelpaa pikanäppäimeksi"); Alas(N.VasenCtrl, N.VasenAlt, 0x44); await Task.Delay(60); Ylos(0x44, N.VasenAlt, N.VasenCtrl); await Odota(() => uusi != null); Sama(uusi, new(Muunnin.Ctrl | Muunnin.Alt, 0x44), "pikanäppäin tallentuu painamalla");
        // kaksi peräkkäin, ensimmäinen hidas
        Tyhjaa(); kentta.Focus(); pilvi.Teksti = n => "x" + n; pilvi.ViiveMs = 900; Alas(N.OikeaCtrl); await Task.Delay(500); Ylos(N.OikeaCtrl); await Task.Delay(250); pilvi.ViiveMs = 10; Alas(N.OikeaCtrl); await Task.Delay(500); Ylos(N.OikeaCtrl); await Odota(() => kentta.Text.Count(c => c == 'x') == 2); var x = kentta.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(t => int.Parse(t[1..])).ToList(); On(x.Count == 2 && x[0] < x[1], "peräkkäiset sanelut oikeassa järjestyksessä: " + kentta.Text);
        // oikea mikrofoni: koneessa ei välttämättä ole sellaista, mutta ohjelma ei saa kaatua
        var tila = ""; var m = new Mikrofoni(s.Y.Asetukset); long tavuja = 0; m.Aloita(false, () => tila = "alkoi", d => Interlocked.Add(ref tavuja, d.Length), v => tila = v.ToString()); await Odota(() => tila.Length > 0, 4000); await m.Lopeta(); u.AppendLine($"tieto  oikea mikrofoni: {(tila.Length > 0 ? tila : "ei vastausta")}, {tavuja} tavua, laitteita {Mikrofoni.Kaikki().Count}"); On(tila.Length > 0, "mikrofoni vastaa tai kertoo puuttuvansa");
        // ilmaisin, valikko ja pääikkuna aukeavat
        using (var il = new Ilmaisin(s)) { il.Paivita(); var v = il.Valikko(); v.PlacementTarget = i; v.IsOpen = true; await Task.Delay(300); On(v.IsOpen && v.Items.Count >= 7, "ilmaisinalueen valikko aukeaa"); v.IsOpen = false; } s.Avaa(Sivu.Asetukset); await Task.Delay(400); On(s.Paaikkuna!.Nayttamo is AsetusSivu, "asetukset aukeavat");
        var valinnat = ((AsetusSivu)s.Paaikkuna.Nayttamo!).Sisus.Children.OfType<NappainValinnat>().Single(); s.Paaikkuna.Activate(); await Task.Delay(200); valinnat.Kuuntele(); On(s.Koukku.Logiikka.Tallentaa, "pikanäppäimen valinta kuuntelee"); i.Activate(); On(await Odota(() => !s.Koukku.Logiikka.Tallentaa, 2000), "valinta peruuntuu, kun siirrytään toiseen ikkunaan"); s.Paaikkuna.Close(); On(!s.Paaikkuna.IsVisible, "sulkeminen piilottaa ikkunan");
        On(!File.Exists(Polut.LokiTiedosto) || !File.ReadAllText(Polut.LokiTiedosto).Contains("testiavain") && !File.ReadAllText(Polut.LokiTiedosto).Contains("Testilause"), "lokissa ei ole avainta eikä tekstiä"); i.Close();
    }

    /// <summary>Oma malli oikealla äänellä samoilla kirjastoilla, jotka tulevat ohjelman mukana.</summary>
    public static int Malli(string malli, string wav, string tulos)
    {
        Polut.Aseta(Path.Combine(Path.GetTempPath(), "kuiskain-mallitesti-" + Environment.ProcessId)); var s = new Sovellus();
        try { using var p = new Paikallinen(malli); var t = Task.Run(() => p.Tunnista(Aani.Lue(wav)!, "en", [])).GetAwaiter().GetResult(); On(t.Length > 0, "malli tunnisti: " + t); foreach (ProcessModule m in Process.GetCurrentProcess().Modules) if (m.ModuleName.StartsWith("vc", StringComparison.OrdinalIgnoreCase) || m.ModuleName.StartsWith("msvcp", StringComparison.OrdinalIgnoreCase) || m.ModuleName.Contains("whisper") || m.ModuleName.StartsWith("ggml")) u.AppendLine("tieto  " + m.FileName); On(u.ToString().Contains(@"\vcruntime\vcruntime140.dll", StringComparison.OrdinalIgnoreCase), "C++-kirjasto tulee ohjelman mukana"); }
        catch (Exception e) { On(false, "malli: " + e); }
        return Loppu(tulos);
    }

    /// <summary>Asentaa ja poistaa oikeisiin paikkoihin. Siksi vain GitHubin koneella (CI=true), jotta kenenkään omaa asennusta ei poisteta.</summary>
    public static int Asennustesti(string? tiedosto)
    {
        if (Environment.GetEnvironmentVariable("CI") != "true") { u.AppendLine("Vain testikoneella (CI=true)."); return Loppu(tiedosto) | 1; }
        try
        {
            Asennus.Asenna(); On(File.Exists(Asennus.Kohde) && new FileInfo(Asennus.Kohde).Length == new FileInfo(Environment.ProcessPath!).Length, "ohjelma kopioitui"); On(File.Exists(Asennus.Pikakuvake), "pikakuvake Käynnistä-valikossa");
            using (var r = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Kuiskain")) Sama(r?.GetValue("DisplayName") as string, "Kuiskain", "näkyy asennetuissa sovelluksissa");
            Asennus.Kirjautuessa = true; On(Asennus.Kirjautuessa, "käynnistys kirjautuessa päälle"); Asennus.Kirjautuessa = false; On(!Asennus.Kirjautuessa, "käynnistys kirjautuessa pois");
            bool Kaynnissa() { if (!Mutex.TryOpenExisting(Ohjelma.Lukko, out var m)) return false; m.Dispose(); return true; }
            Asennus.KaynnistaAsennettu("--asennettu"); var a = Stopwatch.StartNew(); while (!Kaynnissa() && a.ElapsedMilliseconds < 30000) Thread.Sleep(100); On(Kaynnissa(), $"asennettu ohjelma käynnistyi ({a.ElapsedMilliseconds} ms)"); Thread.Sleep(4000);
            On(Process.GetProcessesByName("Kuiskain").Any(p => p.MainWindowHandle != 0 && p.Id != Environment.ProcessId), "käyttöönotto näkyy ruudulla"); Asennus.KaynnistaAsennettu("--hiljaa"); Thread.Sleep(3000); Sama(Process.GetProcessesByName("Kuiskain").Count(p => p.Id != Environment.ProcessId), 1, "vain yksi kerrallaan");
            Asennus.Asenna(); On(!Kaynnissa(), "uusi asennus sulkee vanhan"); Asennus.Poista(true); On(!Directory.Exists(Asennus.Kansio), "ohjelma poistui"); On(!File.Exists(Asennus.Pikakuvake), "pikakuvake poistui"); On(!Directory.Exists(Polut.Juuri), "tiedot poistuivat"); using var j = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Kuiskain"); On(j == null, "rekisteri siivottu");
        }
        catch (Exception e) { On(false, "asennus: " + e); }
        return Loppu(tiedosto);
    }
}
