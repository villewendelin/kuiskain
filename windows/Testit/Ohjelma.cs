using System.Collections.Concurrent;
using System.Diagnostics;
using Kuiskain.Testit;
using Kuiskain.Ydin;

// Käyttö: Testit                     kaikki testit
//         Testit --siisti            rivit vakiosyötteestä siistijän läpi (vastaavuustesti Macin versioon)
//         Testit --malli M wav...    oikea tunnistus omalla mallilla
Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args is ["--siisti", ..])
{
    var a = new Asetukset(); var s = new Sanasto(); a.T.Kieli = "fi";
    using var sisaan = new StreamReader(Console.OpenStandardInput(), System.Text.Encoding.UTF8);
    while (sisaan.ReadLine() is { } r) Console.WriteLine(Siistija.Kaikki(r, a.T, s.T.Korvaukset));
    return 0;
}
if (args is ["--malli", var malli, .. var aanet])
{
    using var p = new Paikallinen(malli);
    foreach (var w in aanet) { var d = Aani.Lue(w)!; var t = Stopwatch.StartNew(); Console.WriteLine($"{Path.GetFileName(w)} | {d.Length / 32000.0:0.0} s | {await p.Tunnista(d, "fi", ["Jyväskylä"])} | {t.Elapsed.TotalSeconds:0.00} s"); }
    return 0;
}
return await Testit.Aja();

static class Testit
{
    static int ok, vika; static readonly string juuri = Path.Combine(Path.GetTempPath(), "kuiskain-testi-" + Guid.NewGuid().ToString("N")[..8]);
    static void On(bool e, string n) { if (e) ok++; else { vika++; Console.WriteLine("  VIKA: " + n); } }
    static void Sama<T>(T saatu, T odotettu, string n) => On(EqualityComparer<T>.Default.Equals(saatu, odotettu), $"{n}: saatiin [{saatu}], odotettiin [{odotettu}]");
    static void Otsikko(string s) => Console.WriteLine("## " + s);
    static void UusiKansio() => Polut.Aseta(Path.Combine(juuri, Guid.NewGuid().ToString("N")[..8]));

    public static async Task<int> Aja()
    {
        try
        {
            Tekstit.Valitse("fi");
            TekstitTesti(); AsetuksetTesti(); SanastoTesti(); SiistijaTesti(); AaniTesti(); MuunninTesti(); NappainTesti(); HistoriaTesti();
            await PilviTesti(); await LatausTesti(); await PaivitysTesti();
            Kulku(KulkuTesti); Kulku(VikaTesti); Kulku(PalautusTesti);
        }
        catch (Exception e) { vika++; Console.WriteLine("KAATUI: " + e); }
        try { Directory.Delete(juuri, true); } catch (IOException) { }
        Console.WriteLine($"\n{ok} ok, {vika} vikaa"); return vika == 0 ? 0 : 1;
    }

    static void TekstitTesti()
    {
        Otsikko("tekstit");
        foreach (var (k, (fi, en)) in Tekstit.T)
        {
            On(fi.Length > 0 && en.Length > 0, "tyhjä teksti " + k);
            for (var i = 0; i < 3; i++) Sama(en.Contains($"{{{i}}}"), fi.Contains($"{{{i}}}"), $"paikka {{{i}}} avaimessa {k}");
        }
        foreach (var v in Enum.GetValues<VirheLaji>()) { On(Tekstit.T.ContainsKey("virhe" + v), "virheteksti " + v); On(Tekstit.Nyt.Varalla(v).Contains(' '), "varalla " + v); }
        foreach (var n in Nappaimet.Pitovalinnat) On(!Tekstit.Nyt.Pitonimi(n).StartsWith("0x"), "näppäimen nimi " + n);
        // Jokainen koodissa käytetty avain on olemassa.
        var k0 = AppContext.BaseDirectory; while (k0 != null && !Directory.Exists(Path.Combine(k0, "Ydin"))) k0 = Path.GetDirectoryName(k0);
        if (k0 == null) return;
        var kaytetyt = Directory.GetFiles(k0, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("/obj/") && !f.Contains("\\obj\\")).SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "(?:\\bK|Tekstit\\.Nyt)(?:\\[|\\.M\\()\"(\\w+)\"").Select(m => m.Groups[1].Value)).ToHashSet();
        On(kaytetyt.Count > 10, "avaimia löytyi koodista"); foreach (var a in kaytetyt) On(Tekstit.T.ContainsKey(a), "koodissa on tuntematon avain " + a);
    }

    static void AsetuksetTesti()
    {
        Otsikko("asetukset"); UusiKansio();
        var a = new Asetukset(); Sama(a.T.Pitonappain, Nappaimet.OikeaCtrl, "oletuspito"); Sama(a.T.Pikanappain!.ToString(), "Ctrl + Alt + ␣", "oletuspika"); Sama(a.T.LahetaEnterilla, false, "enter oletus"); Sama(a.T.AanetPaivia, 30, "äänet oletus");
        a.Muuta(t => { t.Pikanappain = null; t.Pitonappain = Nappaimet.F1 + 8; t.Kieli = "sv"; });
        var b = new Asetukset(); Sama(b.T.Pikanappain, null, "poistettu pika säilyy"); Sama(b.T.Pitonappain, 0x78, "F9 säilyy"); Sama(b.T.Kieli, "sv", "kieli säilyy");
        File.WriteAllText(Polut.Asetukset, "{\"kieli\":\"en\"}"); b = new(); Sama(b.T.Kieli, "en", "osittainen tiedosto"); Sama(b.T.NopeaPainallus, true, "puuttuva kenttä saa oletuksen");
        File.WriteAllText(Polut.Asetukset, "{rikki"); b = new(); Sama(b.T.Tapa, "pilvi", "rikkinäinen tiedosto ei kaada");
        Sama(Kielet.Oletus(new System.Globalization.CultureInfo("nb-NO")), "no", "norja"); Sama(Kielet.Oletus(new System.Globalization.CultureInfo("fi-FI")), "fi", "suomi"); Sama(Kielet.Oletus(new System.Globalization.CultureInfo("sw-KE")), "auto", "tuntematon kieli"); Sama(Kielet.Oletus(new System.Globalization.CultureInfo("en-US"), "FI"), "fi", "englanninkielinen kone Suomessa"); Sama(Kielet.Oletus(new System.Globalization.CultureInfo("sv-FI"), "FI"), "sv", "ruotsinkielinen kone Suomessa");
        Sama(AvainMuoto.Siisti("  sk_0123456789abcdef0123 \n"), "sk_0123456789abcdef0123", "avain siistitään"); Sama(AvainMuoto.Siisti("lyhyt"), null, "lyhyt avain"); Sama(AvainMuoto.Siisti("tässä on avain joka ei kelpaa ollenkaan"), null, "lause ei ole avain");
    }
    static void SanastoTesti()
    {
        Otsikko("sanasto"); UusiKansio();
        var s = new Sanasto(); s.Lisaa("Jyväskylä"); s.Lisaa("jyväskylä"); Sama(s.T.Sanat.Count, 1, "sama sana kerran"); s.Lisaa("<b>"); Sama(s.T.Sanat.Count, 1, "kielletyt merkit");
        for (var i = 0; i < 150; i++) s.Lisaa("sana" + i); Sama(s.Mallille().Count, 100, "enintään 100 sanaa");
        for (var i = 0; i < 50; i++) s.Lisaa(new string('x', 45) + i); On(s.Mallille().Sum(x => x.Length) <= 1000, "enintään 1000 merkkiä");
        s.Lisaa("Jyväs kylä", "Jyväskylä"); s.Lisaa("a", "a"); Sama(s.T.Korvaukset.Count, 1, "sama korvaus ei kelpaa"); Sama(new Sanasto().T.Korvaukset[0].Oikein, "Jyväskylä", "tallentuu");
        File.WriteAllText(Polut.Sanasto, "{\"sanat\":[\"A\"],\"korvaukset\":[{\"id\":\"5F83E0D5-8F73-4C79-AE57-753F316E10E1\",\"vaarin\":\"x\",\"oikein\":\"y\"}]}"); Sama(new Sanasto().T.Korvaukset[0].Vaarin, "x", "Macin tiedosto aukeaa");
    }
    static void SiistijaTesti()
    {
        Otsikko("siistijä (vastaavuus Maciin: vastaavuus.sh)");
        var a = new AsetusTiedot { Kieli = "fi" }; Korvaus[] k = [new("Jyväs kylä", "Jyväskylä"), new("Erik", "Eric"), new("hinta", "$1 {x}")];
        string S(string t) => Siistija.Kaikki(t, a, k);
        Sama(S("Öö, niin mennään Jyväs kylään."), "Niin mennään Jyväskylään.", "täytesana ja taivutus"); Sama(S("viiskyt yheksän euroa"), "59 euroa", "numero"); Sama(S("erikseen Erikille"), "erikseen Ericille", "sanan osa ei vaihdu"); Sama(S("hinta"), "$1 {x}", "erikoismerkit korvauksessa");
        a.Kieli = "en"; Sama(S("Mmm, viiskyt yheksän"), "Mmm, viiskyt yheksän", "vain suomi siistitään"); Sama(S(""), "", "tyhjä");
        var t0 = Stopwatch.StartNew(); a.Kieli = "fi"; S(string.Concat(Enumerable.Repeat("no niin niinku sanoin, että ohje-, ohjeet on tehty ja viiskyt yheksän euroa. ", 400))); On(t0.ElapsedMilliseconds < 3000, $"pitkä teksti {t0.ElapsedMilliseconds} ms");
    }
    static void AaniTesti()
    {
        Otsikko("ääni"); UusiKansio();
        var d = Siniaalto(1); var p = Path.Combine(Polut.Aanet, "x.pcm"); File.WriteAllBytes(p, d); Aani.Pakkaa(p);
        On(!File.Exists(p), "raaka poistuu"); On(Aani.Lue(Path.ChangeExtension(p, ".wav"))!.SequenceEqual(d), "wav on sama kuin raaka"); File.WriteAllText(p, "RIFFroskaa"); On(Aani.Rms(new byte[100]) == 0, "hiljaisuus"); On(Math.Abs(Aani.Rms(d) - 0.3 / Math.Sqrt(2)) < 0.01, "taso");
        var rikki = Path.Combine(Polut.Aanet, "r.wav"); File.WriteAllText(rikki, "RIFFroskaa"); Sama(Aani.Lue(rikki), null, "rikkinäinen wav");
    }
    public static byte[] Siniaalto(double s, double hz = 440, int taajuus = 16000) => Aani.Tavuiksi([.. Enumerable.Range(0, (int)(s * taajuus)).Select(i => (float)(0.3 * Math.Sin(2 * Math.PI * hz * i / taajuus)))]);
    static void MuunninTesti()
    {
        Otsikko("näytteenottotaajuuden muunnos");
        foreach (var f in new[] { 8000, 16000, 22050, 44100, 48000, 96000 })
        {
            float[] Aja(double hz) { var x = Enumerable.Range(0, f * 2).Select(i => (float)(0.3 * Math.Sin(2 * Math.PI * hz * i / f))).ToArray(); var m = new Taajuusmuunnin(f); var u = new List<float>(); for (var i = 0; i < x.Length; i += 441) u.AddRange(m.Syota(x.AsSpan(i, Math.Min(441, x.Length - i)))); return [.. u]; }
            double Rms(float[] y) { var k = y[4000..^4000]; return Math.Sqrt(k.Average(v => v * v)); }
            var y = Aja(1000); On(Math.Abs(y.Length - 32000) < 60, $"{f}: pituus {y.Length}"); On(Math.Abs(Rms(y) - 0.2121) < 0.004, $"{f}: 1 kHz säilyy {Rms(y):0.0000}");
            var virhe = 0.0; for (var i = 4000; i < 28000; i++) virhe = Math.Max(virhe, Math.Abs(y[i] - 0.3 * Math.Sin(2 * Math.PI * 1000 * i / 16000.0))); On(virhe < 0.01, $"{f}: muoto säilyy {virhe:0.0000}");
            if (f >= 44100) On(Rms(Aja(11000)) < 0.002, $"{f}: 11 kHz ei laskostu {Rms(Aja(11000)):0.0000}");
        }
    }

    // ---- näppäimet
    sealed class Nap
    {
        public readonly HashSet<int> Alhaalla = []; public readonly List<string> T = []; public readonly NappainLogiikka L; public long Nyt = 1000;
        public Nap(int pito, Yhdistelma? pika = null) { L = new(Alhaalla.Contains) { Pito = pito, Pika = pika, Alas = () => T.Add("alas"), Ylos = k => T.Add(k < 0.3 ? "nopea" : "ylos"), Vaihda = () => T.Add("vaihda"), Peru = () => T.Add("peru"), Keskeyta = () => T.Add("keskeyta"), Naamioi = () => T.Add("naamio") }; }
        public bool A(int vk, int s = 0) { var n = L.Kasittele(vk, s, true, Nyt); if (!n) Alhaalla.Add(vk); return n; }
        public bool Y(int vk, int s = 0) { var n = L.Kasittele(vk, s, false, Nyt); Alhaalla.Remove(vk); return n; }
        public Nap O(int ms) { Nyt += ms; return this; }
        public string Tulos { get { var x = string.Join(" ", T); T.Clear(); return x; } }
    }
    static void NappainTesti()
    {
        Otsikko("näppäimet"); const int C = 0x43, V = 0x20;
        var n = new Nap(Nappaimet.OikeaCtrl, new(Muunnin.Ctrl | Muunnin.Alt, V));
        n.A(0xA3); n.O(500).A(0xA3); n.O(500).Y(0xA3); Sama(n.Tulos, "alas ylos", "pito ja näppäintoisto");
        n.A(0xA3); n.O(100).Y(0xA3); Sama(n.Tulos, "alas nopea", "nopea painallus");
        n.A(0xA3); n.O(100).A(C); n.O(50).Y(C); n.A(0xA3); n.O(500).Y(0xA3); Sama(n.Tulos, "alas keskeyta", "Ctrl+C ei sanele, eikä toisto aloita uutta");
        n.A(0xA3); n.O(1500).A(C); n.Y(C); n.O(10).Y(0xA3); Sama(n.Tulos, "alas ylos", "myöhempi näppäily ei keskeytä");
        n.A(0xA0); n.A(0xA3); n.O(400).Y(0xA3); n.Y(0xA0); Sama(n.Tulos, "", "Shift+Ctrl ei aloita");
        n.A(0xA2); n.A(0xA4); On(n.A(V), "pikanäppäin niellään"); On(n.A(V), "toisto niellään"); On(n.Y(V), "irrotus niellään"); n.Y(0xA4); n.Y(0xA2); Sama(n.Tulos, "naamio vaihda", "Ctrl+Alt+välilyönti kerran");
        n.A(0xA2); n.A(0xA4); n.A(0xA0); On(!n.A(V), "ylimääräinen Shift ei kelpaa"); n.Y(V); n.Y(0xA0); n.Y(0xA4); n.Y(0xA2); Sama(n.Tulos, "", "väärä yhdistelmä");
        On(!n.A(0x1B), "Esc kulkee, kun ei äänitetä"); n.Y(0x1B); n.L.Aanittaa = true; n.A(0xA3); n.O(2000); On(n.A(0x1B), "Esc niellään"); n.Y(0x1B); n.Y(0xA3); Sama(n.Tulos, "alas peru", "Esc peruu eikä irrotus tee mitään"); n.L.Aanittaa = false;
        n.A(0xA3); n.O(200); n.Alhaalla.Add(1); n.L.Tarkista(n.Nyt); n.Alhaalla.Remove(1); n.Y(0xA3); Sama(n.Tulos, "alas keskeyta", "Ctrl+napsautus");
        n.A(0xA3); n.O(3000); n.Alhaalla.Remove(0xA3); n.L.Tarkista(n.Nyt); n.L.Tarkista(n.Nyt); Sama(n.Tulos, "alas ylos", "kuulematta jäänyt irrotus"); n.A(0xA3); n.O(400).Y(0xA3); Sama(n.Tulos, "alas ylos", "seuraava painallus toimii");

        n = new(Nappaimet.OikeaAlt);          // suomalainen näppäimistö: AltGr lähettää myös vasemman Ctrl:n
        void AltGrA() { n.A(0xA2, 0x21D); n.A(0xA5); } void AltGrY() { n.Y(0xA2, 0x21D); n.Y(0xA5); }
        AltGrA(); n.O(800); AltGrY(); Sama(n.Tulos, "naamio alas ylos", "AltGr pohjassa"); AltGrA(); n.O(80).A(0x32); n.Y(0x32); AltGrY(); Sama(n.Tulos, "naamio alas keskeyta", "@-merkki ei sanele");
        AltGrA(); n.O(400).A(0xA2, 0x21D); n.A(0xA5); n.O(400); AltGrY(); Sama(n.Tulos, "naamio alas ylos", "AltGr-toisto");
        n = new(Nappaimet.VasenCtrl); n.A(0xA2, 0x21D); n.A(0xA5); n.O(500).Y(0xA2, 0x21D); n.Y(0xA5); Sama(n.Tulos, "", "AltGr ei ole vasen Ctrl"); n.A(0xA2, 0x1D); n.O(500).Y(0xA2, 0x1D); Sama(n.Tulos, "alas ylos", "vasen Ctrl");
        n = new(Nappaimet.VasenCtrl, new(Muunnin.Ctrl | Muunnin.Alt, V)); n.A(0xA2); n.O(300).A(0xA4); n.O(100); On(n.A(V), "pika niellään"); n.Y(V); n.Y(0xA4); n.O(300).Y(0xA2); Sama(n.Tulos, "alas keskeyta naamio vaihda", "pitonäppäin on osa pikanäppäintä: aloitus");
        n.L.Aanittaa = true; n.A(0xA2); n.L.Aanittaa = false; n.O(200).A(0xA4); n.O(100).A(V); n.Y(V); Sama(n.Tulos, "alas keskeyta naamio", "lopetus ei aloita uutta"); n.A(V); n.Y(V); Sama(n.Tulos, "naamio vaihda", "toinen välilyönti samalla otteella toimii"); n.Y(0xA4); n.Y(0xA2); n.Tulos.ToString();
        n.L.Aanittaa = true; n.A(0xA4); n.A(0xA2); n.A(V); n.Y(V); n.Y(0xA2); n.Y(0xA4); Sama(n.Tulos, "naamio vaihda", "Alt ensin: pikanäppäin lopettaa"); n.L.Aanittaa = false;
        n = new(Nappaimet.VasenCtrl, new(Muunnin.Ctrl, V)); n.A(0xA2); n.O(2500).A(V); n.Y(V); n.O(300).Y(0xA2); Sama(n.Tulos, "alas keskeyta vaihda", "sama hitaasti painettuna");
        n = new(Nappaimet.Ei, new(Muunnin.Ctrl | Muunnin.Alt, 0x45)); n.A(0xA2, 0x21D); n.A(0xA5); On(!n.A(0x45), "AltGr+E kirjoittaa euron, vaikka pikanäppäin on Ctrl+Alt+E"); n.Y(0x45); n.Y(0xA2, 0x21D); n.Y(0xA5); n.A(0xA2); n.A(0xA4); On(n.A(0x45), "Ctrl+Alt+E toimii"); n.Y(0x45); n.Y(0xA4); n.Y(0xA2); Sama(n.Tulos, "naamio vaihda", "AltGr ei laukaise");
        n = new(Nappaimet.CapsLock); On(n.A(0x14), "Caps Lock niellään"); n.O(500); On(n.A(0x14), "toisto niellään"); n.L.Tarkista(n.Nyt); n.L.Tarkista(n.Nyt); On(n.Y(0x14), "irrotus niellään"); Sama(n.Tulos, "alas ylos", "Caps Lock");
        n = new(Nappaimet.Ei, new(Muunnin.Ei, 0x77)); n.A(0xA3); n.O(500).Y(0xA3); On(n.A(0x77), "F8 niellään"); n.Y(0x77); Sama(n.Tulos, "vaihda", "vain pikanäppäin F8");

        n = new(Nappaimet.OikeaCtrl, new(Muunnin.Ctrl, 0x44)); Yhdistelma? saatu = null; var kutsuja = 0; void T() { saatu = null; kutsuja = 0; n.L.Tallenna(y => { saatu = y; kutsuja++; }); }
        T(); On(n.A(C), "pelkkä kirjain niellään"); n.Y(C); n.A(0xA2); On(n.A(0x56), "Ctrl+V niellään"); n.Y(0x56); n.Y(0xA2); n.A(0xA2, 0x21D); n.A(0xA5); n.A(0x32); n.Y(0x32); n.A(V); n.Y(V); n.Y(0xA2, 0x21D); n.Y(0xA5); n.A(0xA4); On(!n.A(0x09), "Alt+Tab toimii valinnan aikana"); n.Y(0x09); n.A(0x73); n.Y(0x73); n.Y(0xA4); Sama(kutsuja, 0, "kirjain, Ctrl+V, AltGr-merkit ja Alt+F4 eivät kelpaa"); n.A(0xA2); n.A(0xA4); n.A(0x44); n.Y(0x44); n.Y(0xA4); n.Y(0xA2); Sama(saatu, new(Muunnin.Ctrl | Muunnin.Alt, 0x44), "tallennus"); n.Tulos.ToString(); Sama(n.Tulos, "", "tallennus ei sanele");
        T(); n.A(0x1B); n.Y(0x1B); On(kutsuja == 1 && saatu == null, "Esc peruu tallennuksen"); T(); n.A(0x78); n.Y(0x78); Sama(saatu?.ToString(), "F9", "F9 yksin kelpaa"); T(); n.A(0xA3); n.A(V); n.Y(V); n.Y(0xA3); Sama(saatu?.ToString(), "Ctrl + ␣", "oikea Ctrl yhdistelmässä"); T(); n.L.Tallenna(null); On(!n.L.Tallentaa, "valinnan voi perua"); On(!n.A(C), "näppäimet palaavat käyttöön"); n.Y(C); n.A(0xA3); n.O(500).Y(0xA3); Sama(n.Tulos, "alas ylos", "pito toimii tallennuksen jälkeen");
    }

    static void HistoriaTesti()
    {
        Otsikko("historia"); UusiKansio(); var h = new Historia(); var t = DateTimeOffset.Now;
        h.Lisaa(new("a", t, 1, "eka äö€", "r", "pilvi", 0.2)); h.Lisaa(new("c", t.AddSeconds(2), 1, "kolmas", "r", "pilvi", 0.2)); h.Lisaa(new("b", t.AddSeconds(1), 1, "toka", "r", "pilvi", 0.2)); h.Lisaa(new("a", t, 1, "eka korjattu", "r", "pilvi", 0.2));
        File.AppendAllText(Polut.Historia, "{\"id\":\"katk"); var u = new Historia(); Sama(string.Join(",", u.Rivit.Select(r => r.Teksti)), "kolmas,toka,eka korjattu", "järjestys, korjaus ja katkennut rivi");
        u.Poista("c"); u = new Historia(); Sama(string.Join(",", u.Rivit.Select(r => r.Id)), "b,a", "yhden poisto säilyy");
        string F(string n, int paivia) { var f = Path.Combine(Polut.Aanet, n); File.WriteAllText(f, "x"); File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-paivia).AddMinutes(-1)); return f; }
        foreach (var (id, l) in new[] { ("ok", "pilvi"), ("ep", "virhe"), ("hi", "hiljainen"), ("tuore", "pilvi") }) u.Lisaa(new(id, t, 1, "", "", l, 0));
        var ok1 = F("ok.wav", 8); var ep = F("ep.wav", 8); var hi = F("hi.wav", 0); var tuore = F("tuore.wav", 1); var kesken = F("kesken.pcm", 40);
        u.Siivoa(30); On(File.Exists(ok1), "8 vrk säilyy, kun raja on 30"); u.Siivoa(7); On(!File.Exists(ok1) && File.Exists(tuore), "8 vrk poistuu, kun raja on 7"); On(!File.Exists(ep), "vanha epäonnistunutkin poistuu rajan mukaan"); ep = F("ep.wav", 50);
        u.Siivoa(0); On(File.Exists(ep), "0 päivää: epäonnistunut säilyy"); On(!File.Exists(tuore) && !File.Exists(hi), "0 päivää: muut poistuvat"); On(File.Exists(kesken), "kesken jäänyt ääni säilyy palautukseen"); var uusi = kesken;
        u.Tyhjenna(); Sama(new Historia().Rivit.Count, 0, "tyhjennys"); On(!File.Exists(uusi), "tyhjennys poistaa äänet");
    }

    // ---- pilvi
    static async Task<(string? T, VirheLaji? V, double S)> Sanele(double s, double aika = 2.5, bool tahdissa = false, string osoite = "")
    {
        var d = Siniaalto(s); var p = new PilviYhteys("avain-testi-0123456789", "fi", ["Jyväs & kylä", "C++"]);
        for (var i = 0; i < d.Length; i += 3200) { p.Syota(d[i..Math.Min(i + 3200, d.Length)]); if (tahdissa) await Task.Delay(100); }
        var t = Stopwatch.StartNew(); try { return (await p.Viimeistele(new byte[3200], TimeSpan.FromSeconds(aika)), null, t.Elapsed.TotalSeconds); } catch (TunnistusVirhe v) { return (null, v.Laji, t.Elapsed.TotalSeconds); }
    }
    static async Task PilviTesti()
    {
        Otsikko("pilviyhteys valepalvelimella"); UusiKansio();
        using (var v = new Valepalvelin()) { PilviYhteys.Osoite = v.Osoite; var r = await Sanele(2); Sama(r.T, "Testilause numero 1.", "normaali"); Sama(v.Tavuja, 2 * 32000 + 3200, "kaikki ääni perille"); Sama(v.Avain, "avain-testi-0123456789", "avain otsikossa"); On(v.Kysely.Contains("model_id=scribe_v3_live&language_code=fi&audio_format=pcm_16000&commit_strategy=manual&keyterms=Jyv%C3%A4s%20%26%20kyl%C3%A4&keyterms=C%2B%2B"), "osoite: " + v.Kysely); Sama(await PilviYhteys.TestaaAvain("x-0123456789-0123456789"), null, "avaimen kokeilu onnistuu"); On(!v.Kysely.Contains("language_code"), "tunnista itse jättää kielen pois"); }
        using (var v = new Valepalvelin(Kaytos.EiVastaa)) { PilviYhteys.Osoite = v.Osoite; var p = new PilviYhteys("a", "fi", []); On(!p.OnJumissa, "alussa ei jumissa"); await Task.Delay(1700); On(p.OnJumissa && !p.OnVirhe, "1,5 s jälkeen jumissa"); p.Peru(); var r = await Sanele(1, 1); Sama(r.V, VirheLaji.AikaLoppui, "yhteys ei aukea"); On(r.S < 1.5, "aikaraja pitää"); }
        { var l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); l.Start(); var portti = ((System.Net.IPEndPoint)l.LocalEndpoint).Port; l.Stop(); PilviYhteys.Osoite = $"ws://127.0.0.1:{portti}/x"; var r = await Sanele(1); Sama(r.V, VirheLaji.EiYhteytta, "portti kiinni"); }
        using (var v = new Valepalvelin(Kaytos.Katkaise)) { PilviYhteys.Osoite = v.Osoite; var r = await Sanele(3); Sama(r.V, VirheLaji.EiYhteytta, "katkeaa kesken"); On(r.S < 2, $"katko huomataan heti ({r.S:0.0} s)"); }
        using (var v = new Valepalvelin(Kaytos.Virhe)) { PilviYhteys.Osoite = v.Osoite; Sama((await Sanele(1, 2.5, true)).V, VirheLaji.EiYhteytta, "virheviesti"); }
        using (var v = new Valepalvelin(Kaytos.Kiintio)) { PilviYhteys.Osoite = v.Osoite; Sama((await Sanele(1, 2.5, true)).V, VirheLaji.KiintioLoppui, "kiintiö loppui"); }
        using (var v = new Valepalvelin(Kaytos.VaaraAvain)) { PilviYhteys.Osoite = v.Osoite; Sama((await Sanele(1)).V, VirheLaji.AvainEiKelpaa, "väärä avain"); Sama(await PilviYhteys.TestaaAvain("x"), VirheLaji.AvainEiKelpaa, "avaimen kokeilu huomaa väärän"); }
        using (var v = new Valepalvelin(Kaytos.EiLoppua)) { PilviYhteys.Osoite = v.Osoite; Sama((await Sanele(1, 0.8)).V, VirheLaji.AikaLoppui, "vastaus ei tule"); }
        using (var v = new Valepalvelin(Kaytos.Osissa)) { PilviYhteys.Osoite = v.Osoite; Sama((await Sanele(95, 5)).T, "Osa 1. Osa 2. Osa 3. Osa 4. Loppu.", "pitkä sanelu osissa"); }
        On(!File.ReadAllText(Polut.LokiTiedosto).Contains("avain-testi"), "avain ei ole lokissa");
    }

    static async Task LatausTesti()
    {
        Otsikko("mallin lataus"); UusiKansio(); var d = new byte[3_000_000]; new Random(1).NextBytes(d); var summa = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(d));
        using var p = new Tiedostopalvelin(d); var k = Polut.Malli; var viim = 0.0; var e = new Suora(x => viim = x);
        await MalliLataus.Lataa(k, e, default, p.Osoite, summa, d.Length); On(File.ReadAllBytes(k).SequenceEqual(d) && viim == 1, "koko lataus");
        File.Delete(k); File.WriteAllBytes(k + ".kesken", d[..1_000_000]); await MalliLataus.Lataa(k, e, default, p.Osoite, summa, d.Length); On(File.ReadAllBytes(k).SequenceEqual(d) && p.Viimeksi == 1_000_000, "jatkaa kesken jääneestä");
        File.Delete(k); try { await MalliLataus.Lataa(k, e, default, p.Osoite, new string('0', 64), d.Length); On(false, "väärä summa"); } catch (InvalidDataException) { On(!File.Exists(k) && !File.Exists(k + ".kesken"), "väärä summa hylätään"); }
        p.KatkaiseKohdassa = 500_000; try { await MalliLataus.Lataa(k, e, default, p.Osoite, summa, d.Length); On(false, "katko"); } catch (Exception x) when (x is IOException or HttpRequestException or InvalidDataException) { On(!File.Exists(k), "katko ei tuota mallia"); }
        On(File.Exists(k + ".kesken"), "katkon jälkeen osa on tallessa"); p.KatkaiseKohdassa = -1; await MalliLataus.Lataa(k, e, default, p.Osoite, summa, d.Length); On(File.ReadAllBytes(k).SequenceEqual(d), "katkon jälkeen valmiiksi");
    }
    sealed class Suora(Action<double> a) : IProgress<double> { public void Report(double x) => a(x); }
    static async Task PaivitysTesti()
    {
        Otsikko("versiotarkistus"); async Task<string?> V(string tag, string nyt) { using var p = new Tiedostopalvelin(System.Text.Encoding.UTF8.GetBytes($"{{\"tag_name\":\"{tag}\"}}")); return await Paivitys.Uusi(Version.Parse(nyt), p.Osoite); }
        Sama(await V("v2.1", "2.0.0.0"), "2.1", "uudempi"); Sama(await V("v2.0.0", "2.0.0.0"), null, "sama"); Sama(await V("v1.9", "2.0.0"), null, "vanhempi"); Sama(await V("roskaa", "2.0.0"), null, "roska"); Sama(await V("v2.0.10", "2.0.9"), "2.0.10", "numerot, ei aakkoset");
    }

    // ---- koko kulku ilman Windowsia
    sealed class Saie : SynchronizationContext
    {
        readonly BlockingCollection<(SendOrPostCallback, object?)> j = [];
        public override void Post(SendOrPostCallback d, object? s) { try { j.Add((d, s)); } catch (InvalidOperationException) { } }
        public void Aja(Func<Task> f) { var v = Current; SetSynchronizationContext(this); try { var t = f(); t.ContinueWith(_ => j.CompleteAdding(), TaskScheduler.Default); foreach (var (d, s) in j.GetConsumingEnumerable()) d(s); t.GetAwaiter().GetResult(); } finally { SetSynchronizationContext(v); } }
    }
    static void Kulku(Func<Kone, Task> f) { UusiKansio(); var s = new Saie(); s.Aja(() => f(new Kone(s))); }
    sealed class ValeMikki(Kone k) : IMikrofoni
    {
        volatile bool loppu; Task? t;
        public void Aloita(bool oletus, Action alkoi, Action<byte[]> aani, Action<VirheLaji> virhe)
        {
            k.Mikkeja++; k.Oletus = oletus; if (k.MikkiVirhe is { } v) { k.MikkiVirhe = null; virhe(v); return; }
            var mykka = k.Mykka; k.Mykka = false; var hiljaa = k.Hiljainen;
            t = Task.Run(async () => { alkoi(); var d = hiljaa ? new byte[64000] : Siniaalto(2); var a = Stopwatch.StartNew(); long i = 0; while (!loppu) { while (!loppu && i < a.ElapsedMilliseconds * 32) { if (!mykka || i < 32000) aani(d[(int)(i % 64000)..(int)(i % 64000 + 320)]); i += 320; } await Task.Delay(5); } });
        }
        public async Task Lopeta() { loppu = true; if (t != null) await t; }
    }
    sealed class Kone : IAvainsailo, IPaikallinen, ILiitos, IMerkkiaanet
    {
        public string? A = "avain-testi-0123456789"; public bool Malli; public int Mikkeja, Alkuja, Virheita; public bool Oletus, Mykka, Hiljainen, LiitosOk = true; public VirheLaji? MikkiVirhe; public readonly List<string> Liitetyt = [];
        public readonly Ymparisto Y; public readonly Sanelija S; public readonly NappainLogiikka N;
        public Kone(SynchronizationContext s)
        {
            Y = new() { Asetukset = new(), Sanasto = new(), Historia = new(), Avain = this, Paikallinen = this }; Y.Asetukset.T.Kieli = "fi"; S = new(Y, () => new ValeMikki(this), this, this, s) { Kaytossa = true, ViestinAika = TimeSpan.FromMilliseconds(200) };
            N = new(_ => false);
        }
        public string? Lue() => A; public bool Tallenna(string a) { A = a; return true; } public void Poista() => A = null;
        public bool Onko => Malli; public void LataaValmiiksi() { } public Task<string> Tunnista(byte[] pcm, string k, IReadOnlyList<string> s) => Task.FromResult("Omalla koneella.");
        public uint Auki = 7; public uint Kohde() => Auki;
        public Task<LiitosTulos> Liita(string t, bool e, uint k) { if (k != Auki) return Task.FromResult(LiitosTulos.Leikepoydalla); Liitetyt.Add(t + (e ? "⏎" : "")); return Task.FromResult(LiitosOk ? LiitosTulos.Liitetty : LiitosTulos.Leikepoydalla); }
        public void Alku() => Alkuja++; public void Loppu() { } public void Virhe() => Virheita++;
        public async Task Odota(Func<bool> e, int ms = 6000) { var a = Stopwatch.StartNew(); while (!e() && a.ElapsedMilliseconds < ms) await Task.Delay(10); }
        public string Viime => Liitetyt.LastOrDefault() ?? "-";
    }
    static async Task KulkuTesti(Kone k)
    {
        Otsikko("koko kulku"); using var v = new Valepalvelin(); PilviYhteys.Osoite = v.Osoite; var s = k.S;
        s.Alas(); Sama(s.Tila.Laji, TilaLaji.Aanittaa, "äänittää heti"); await Task.Delay(700); On(s.Tasot.Any(x => x > 0.1f), "taso näkyy"); s.Ylos(0.7); Sama(s.Tila.Laji, TilaLaji.Kasittelee, "käsittelee"); await k.Odota(() => k.Liitetyt.Count == 1); Sama(k.Viime, "Testilause numero 1. ", "pito liittää tekstin"); Sama(k.Alkuja, 1, "merkkiääni"); await k.Odota(() => s.Tila.Laji == TilaLaji.Valmis); Sama(s.Tila.Laji, TilaLaji.Valmis, "palaa valmiiksi");
        await Task.Delay(200); Sama(Directory.GetFiles(Polut.Aanet, "*.wav").Length, 1, "ääni wavina"); Sama(k.Y.Historia.Rivit[0].Lahde, "pilvi", "historiassa");
        s.Alas(); s.Ylos(0.1); On(s.Kasivapaa, "nopea painallus jättää päälle"); await Task.Delay(500); s.Alas(); s.Ylos(0.1); await k.Odota(() => k.Liitetyt.Count == 2); Sama(k.Viime, "Testilause numero 2. ", "toinen painallus lopettaa"); On(!s.Aanittaa, "ei jää päälle");
        k.Y.Asetukset.T.NopeaPainallus = false; s.Alas(); s.Ylos(0.1); On(!s.Aanittaa, "nopea painallus pois käytöstä"); k.Y.Asetukset.T.NopeaPainallus = true;
        s.Alas(); await Task.Delay(100); s.Pikanappain(); On(!s.Aanittaa && s.Tila.Laji == TilaLaji.Valmis, "Ctrl+C hylkää hiljaa"); await Task.Delay(300);
        s.Vaihda(); await Task.Delay(1300); s.Peru(); Sama(s.Tila.Viesti, "Peruttu", "perumisen viesti"); await k.Odota(() => k.Y.Historia.Rivit[0].Lahde == "peruttu"); Sama(k.Y.Historia.Rivit[0].Lahde, "peruttu", "peruttu jää historiaan"); Sama(k.Liitetyt.Count, 2, "peruttua ei liitetä"); await Task.Delay(300);
        await s.TunnistaUudelleen(k.Y.Historia.Rivit[0]); On(k.Y.Historia.Rivit[0].Teksti.StartsWith("Testilause"), "perutun saa takaisin");
        k.Y.Asetukset.T.LahetaEnterilla = true; s.Alas(); await Task.Delay(500); s.Ylos(0.5); await k.Odota(() => k.Liitetyt.Count == 3); On(k.Viime.EndsWith(".⏎"), "Enter ilman välilyöntiä: " + k.Viime); k.Y.Asetukset.T.LahetaEnterilla = false;
        // Hidas ensimmäinen, nopea toinen: järjestys säilyy.
        k.Liitetyt.Clear(); v.Teksti = n => "x" + n; var eka = v.Yhteyksia + 1; v.ViiveMs = 900; s.Alas(); await Task.Delay(400); s.Ylos(0.4); await Task.Delay(200); v.ViiveMs = 10; s.Alas(); await Task.Delay(400); s.Ylos(0.4); await k.Odota(() => k.Liitetyt.Count == 2); Sama(string.Join("", k.Liitetyt), $"x{eka} x{eka + 1} ", "puhumisjärjestys");
        k.Liitetyt.Clear(); s.HiljaisuusRaja = TimeSpan.FromSeconds(1.7); k.Hiljainen = true; s.Alas(); await k.Odota(() => !s.Aanittaa); On(!s.Aanittaa, "kuulematta jäänyt irrotus ei jätä mikrofonia päälle"); s.Ylos(3); await Task.Delay(700); k.Hiljainen = true; s.Vaihda(); await k.Odota(() => !s.Aanittaa); On(!s.Aanittaa, "unohtunut äänitys loppuu"); await Task.Delay(700); Sama(k.Liitetyt.Count, 0, "unohtunutta ei liitetä"); Sama(k.Y.Historia.Rivit[0].Lahde, "hiljainen", "hiljainen historiassa"); k.Hiljainen = false;
        k.Y.Asetukset.T.AanetPaivia = 0; var ennen = Directory.GetFiles(Polut.Aanet).Length; s.Alas(); await Task.Delay(500); s.Ylos(0.5); await k.Odota(() => k.Liitetyt.Count == 1); await Task.Delay(200); Sama(Directory.GetFiles(Polut.Aanet).Length, ennen, "ääntä ei säilytetä, kun valinta on ei");
        s.Vaihda(); await Task.Delay(1300); s.Peru(); await Task.Delay(400); Sama(Directory.GetFiles(Polut.Aanet).Length, ennen, "perutun ääntä ei säilytetä, kun valinta on ei"); await Task.Delay(300);
        // vahinkopainallus: ääntä ei lähetetä ennen kuin sanelu on kestänyt sekunnin
        var tavuja = v.Tavuja; s.Alas(); await Task.Delay(800); Sama(v.Tavuja, tavuja, "alle sekunnin ääni pysyy koneella"); s.Pikanappain(); await Task.Delay(300); Sama(v.Tavuja, tavuja, "hylätty sanelu ei lähetä ääntä"); s.Alas(); await Task.Delay(1500); On(v.Tavuja - tavuja > 32000, "sekunnin jälkeen kaikki lähtee"); var n0 = k.Liitetyt.Count; s.Ylos(1.5); await k.Odota(() => k.Liitetyt.Count > n0);
        s.Kaytossa = false; s.Alas(); s.Vaihda(); On(!s.Aanittaa, "ei käytössä ennen käyttöönottoa");
        On(!File.Exists(Polut.LokiTiedosto) || !File.ReadAllText(Polut.LokiTiedosto).Contains("Testilause"), "teksti ei ole lokissa");
    }
    static async Task VikaTesti(Kone k)
    {
        Otsikko("vikatilat"); var s = k.S; async Task Kerta(int ms = 500) { var n = k.Y.Historia.Rivit.Count; s.Alas(); await Task.Delay(ms); s.Ylos(ms / 1000.0); await k.Odota(() => k.Y.Historia.Rivit.Count > n && s.Tila.Laji != TilaLaji.Kasittelee); }
        using (var v = new Valepalvelin(Kaytos.VaaraAvain)) { PilviYhteys.Osoite = v.Osoite; await Kerta(); Sama(s.Tila.Viesti, "Avain ei kelpaa. Ääni on tallessa.", "väärä avain ilman mallia"); Sama(k.Y.Historia.Rivit[0].Lahde, "virhe", "virhe historiassa"); k.Malli = true; await Kerta(); Sama(k.Viime, "Omalla koneella. ", "väärä avain, malli varalla"); Sama(s.Tila.Viesti, "Avain ei kelpaa: oman koneen malli", "syy kerrotaan"); }
        using (var v = new Valepalvelin(Kaytos.Katkaise)) { PilviYhteys.Osoite = v.Osoite; k.Liitetyt.Clear(); await Kerta(1500); Sama(k.Viime, "Omalla koneella. ", "katko kesken sanelun"); }
        using (var v = new Valepalvelin(Kaytos.EiVastaa)) { PilviYhteys.Osoite = v.Osoite; k.Liitetyt.Clear(); s.Alas(); await Task.Delay(2200); On(s.Varalla, "oranssi piste, kun pilvi on jumissa"); var t = Stopwatch.StartNew(); s.Ylos(2.2); await k.Odota(() => k.Liitetyt.Count > 0); Sama(k.Viime, "Omalla koneella. ", "jumittunut yhteys"); On(t.ElapsedMilliseconds < 1000, $"jumissa ei odoteta turhaan ({t.ElapsedMilliseconds} ms)"); await Task.Delay(300); }
        // tunnista uudelleen ilman omaa mallia: kerrotaan pilven oikea virhe
        k.Malli = false; k.Y.Asetukset.T.AanetPaivia = 0; using (var v = new Valepalvelin(Kaytos.Kiintio)) { PilviYhteys.Osoite = v.Osoite; await Kerta(1500); await Task.Delay(300); var m = k.Y.Historia.Rivit[0]; On(Historia.Aanitiedosto(m.Id) != null, "0 päivää: epäonnistuneen ääni on tallessa"); await s.TunnistaUudelleen(m); Sama(s.Tila.Viesti, "ElevenLabsin tunnit loppuivat", "uudelleen: kiintiö"); On(Historia.Aanitiedosto(m.Id) != null, "ääni säilyy epäonnistuneen uuden yrityksen jälkeen"); }
        using (var v = new Valepalvelin(Kaytos.VaaraAvain)) { PilviYhteys.Osoite = v.Osoite; await s.TunnistaUudelleen(k.Y.Historia.Rivit[0]); Sama(s.Tila.Viesti, "Avain ei kelpaa", "uudelleen: avain"); }
        using (var v = new Valepalvelin()) { PilviYhteys.Osoite = v.Osoite; var m = k.Y.Historia.Rivit[0]; await s.TunnistaUudelleen(m); On(k.Y.Historia.Rivit[0].Teksti.StartsWith("Testilause"), "uudelleen onnistuu"); await Task.Delay(100); Sama(Historia.Aanitiedosto(m.Id), null, "0 päivää: ääni poistuu, kun teksti saatiin"); } k.Y.Asetukset.T.AanetPaivia = 30; await Task.Delay(300);
        k.A = null; k.Malli = false; await Kerta(); Sama(s.Tila.Viesti, "Avain puuttuu. Ääni on tallessa.", "avain puuttuu"); Sama(k.Virheita, 3, "virheääni");
        k.Y.Asetukset.T.Tapa = "paikallinen"; k.Malli = true; k.Liitetyt.Clear(); await Task.Delay(300); await Kerta(); Sama(k.Viime, "Omalla koneella. ", "oma kone ilman avainta"); On(s.Tila.Laji == TilaLaji.Valmis, "valittu oma kone ei varoita: " + s.Tila.Viesti);
        k.Liitetyt.Clear(); s.Alas(); await Task.Delay(700); s.Ylos(0.7); k.Auki = 8; await k.Odota(() => s.Tila.Laji == TilaLaji.Viesti); Sama(k.Liitetyt.Count, 0, "toiseen ohjelmaan ei liitetä"); Sama(s.Tila.Viesti, "Teksti on leikepöydällä: Ctrl+V", "ohjelma vaihtui kesken"); await Task.Delay(300);
        Sama(Paikallinen.Aanikonteksti(3 * 16000), 384, "lyhyt sanelu rajataan"); Sama(Paikallinen.Aanikonteksti(10 * 16000), 704, "10 s"); On(Paikallinen.Aanikonteksti(11 * 16000) == null, "pitkä sanelu kokonaan");
        k.LiitosOk = false; await Kerta(); Sama(s.Tila.Viesti, "Teksti on leikepöydällä: Ctrl+V", "liittäminen estetty"); k.LiitosOk = true; await Task.Delay(300);
        k.MikkiVirhe = VirheLaji.EiMikrofonia; var avattu = false; s.MikrofoniEstetty = () => avattu = true; s.Alas(); await Task.Delay(100); Sama(s.Tila.Viesti, "Mikrofoni ei ole käytössä", "ei mikrofonia"); On(avattu && !s.Aanittaa, "asetukset avataan"); await Task.Delay(300);
        s.MikkiVahti = TimeSpan.FromSeconds(0.6); k.Mykka = true; k.Mikkeja = 0; k.Liitetyt.Clear(); s.Alas(); await Task.Delay(2600); On(s.Aanittaa && k.Mikkeja == 2 && k.Oletus, $"mikrofoni irtoaa: jatkuu oletuksella ({k.Mikkeja})"); s.Ylos(2.6); await k.Odota(() => k.Liitetyt.Count > 0); Sama(k.Viime, "Omalla koneella. ", "teksti tulee katkon jälkeen");
    }
    static async Task PalautusTesti(Kone k)
    {
        Otsikko("keskeytynyt sanelu"); using var v = new Valepalvelin(); PilviYhteys.Osoite = v.Osoite;
        File.WriteAllBytes(Path.Combine(Polut.Aanet, "2026-12-29_10-00-00-000.pcm"), Siniaalto(2)); File.WriteAllBytes(Path.Combine(Polut.Aanet, "2026-12-29_10-00-01-000.pcm"), Siniaalto(0.2)); File.WriteAllBytes(Path.Combine(Polut.Aanet, "roska.pcm"), Siniaalto(2));
        await k.S.PalautaKeskeytyneet(); await Task.Delay(200); Sama(k.Y.Historia.Rivit.Count(r => r.Teksti.StartsWith("Testilause")), 2, "palautettu"); Sama(k.Liitetyt.Count, 0, "palautettua ei liitetä"); Sama(Directory.GetFiles(Polut.Aanet, "*.pcm").Length, 0, "ei jää raakaa");
    }
}

sealed class Tiedostopalvelin : IDisposable
{
    readonly System.Net.Sockets.TcpListener l = new(System.Net.IPAddress.Loopback, 0); public long Viimeksi; public int KatkaiseKohdassa = -1;
    public string Osoite => $"http://127.0.0.1:{((System.Net.IPEndPoint)l.LocalEndpoint).Port}/f";
    public Tiedostopalvelin(byte[] d)
    {
        l.Start(); _ = Task.Run(async () => { try { while (true) { using var c = await l.AcceptTcpClientAsync(); var s = c.GetStream(); var o = ""; var b = new byte[4096]; while (!o.Contains("\r\n\r\n")) { var n = await s.ReadAsync(b); if (n == 0) break; o += System.Text.Encoding.ASCII.GetString(b, 0, n); }
            var m = System.Text.RegularExpressions.Regex.Match(o, "(?i)range: bytes=(\\d+)-"); Viimeksi = m.Success ? long.Parse(m.Groups[1].Value) : 0; var osa = d.AsMemory((int)Viimeksi);
            await s.WriteAsync(System.Text.Encoding.ASCII.GetBytes($"HTTP/1.1 {(m.Success ? "206 Partial Content" : "200 OK")}\r\nContent-Length: {osa.Length}\r\nConnection: close\r\n\r\n")); await s.WriteAsync(KatkaiseKohdassa > 0 ? osa[..KatkaiseKohdassa] : osa); await s.FlushAsync(); await Task.Delay(20); } } catch (Exception) { } });
    }
    public void Dispose() => l.Stop();
}
