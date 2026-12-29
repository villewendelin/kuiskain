using System.Runtime.InteropServices;
using System.Windows.Interop;
using Kuiskain.Ydin;

namespace Kuiskain;

/// <summary>Liittää tekstin kursorin kohtaan leikepöydän kautta ja palauttaa leikepöydän entisen sisällön.</summary>
sealed class Liitos : ILiitos, IDisposable
{
    readonly HwndSource ikkuna = new(new HwndSourceParameters("Kuiskaimen leikepöytä") { ParentWindow = -3 /* vain viestejä varten */, Width = 0, Height = 0, WindowStyle = 0 });
    List<(uint Muoto, byte[] Data)>? alkuperainen; uint merkki; DateTime viimeksi = DateTime.MinValue;
    public TimeSpan Palautus = TimeSpan.FromSeconds(1.5);
    static readonly uint eiSeurantaan = RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"), eiHistoriaan = RegisterClipboardFormatW("CanIncludeInClipboardHistory"), eiPilveen = RegisterClipboardFormatW("CanUploadToCloudClipboard"), oleOlio = RegisterClipboardFormatW("DataObject"), oleTiedot = RegisterClipboardFormatW("Ole Private Data");

    public uint Kohde() => Natiivi.Kohdeohjelma();
    public async Task<LiitosTulos> Liita(string teksti, bool enter, uint kohde)
    {
        // Peräkkäiset liitokset odottavat, että kohdeohjelma on ehtinyt lukea edellisen.
        var odota = TimeSpan.FromMilliseconds(500) - (DateTime.UtcNow - viimeksi); if (odota > TimeSpan.Zero) await Task.Delay(odota);
        var nyt = Natiivi.Kohdeohjelma();
        if (kohde != 0 && nyt != 0 && nyt != kohde || Natiivi.EtualaSuojattu()) return await Aseta(Teksti(teksti, false)) ? LiitosTulos.Leikepoydalla : LiitosTulos.EiOnnistunut;
        var ennen = GetClipboardSequenceNumber();
        if (alkuperainen == null || ennen != merkki) alkuperainen = await Lue();
        if (!await Aseta(Teksti(teksti, true))) { alkuperainen = null; Loki.Kirjaa("leikepöytä ei aukea"); return LiitosTulos.EiOnnistunut; }
        merkki = GetClipboardSequenceNumber(); viimeksi = DateTime.UtcNow; var oma = merkki;
        var ok = Laheta(Nappaimet.VasenCtrl, 0x56); if (!ok) Loki.Kirjaa("liittäminen estettiin"); else _ = Palauta(oma);
        if (!ok) { alkuperainen = null; return LiitosTulos.Leikepoydalla; }
        if (enter) { await Task.Delay(180); if (Natiivi.Kohdeohjelma() == nyt) Laheta(0, 0x0D); }        // kohdeohjelma ehtii liittää tekstin ensin
        return LiitosTulos.Liitetty;
    }
    /// <summary>Näppäily niin, että käyttäjän juuri nyt pohjassa pitämät muuntimet eivät muuta sitä toiseksi pikanäppäimeksi.</summary>
    static bool Laheta(int muunnin, int nappain)
    {
        int[] muut = [Nappaimet.VasenAlt, Nappaimet.OikeaAlt, Nappaimet.VasenShift, Nappaimet.OikeaShift, Nappaimet.VasenWin, Nappaimet.OikeaWin];
        var alhaalla = muut.Where(Natiivi.Alhaalla).ToList(); var ctrl = new[] { Nappaimet.VasenCtrl, Nappaimet.OikeaCtrl }.Where(Natiivi.Alhaalla).ToList();
        var s = new List<(int, bool)>();
        if (alhaalla.Count > 0) { s.Add((0xE8, false)); s.Add((0xE8, true)); }
        foreach (var k in alhaalla) s.Add((k, true));
        if (muunnin == 0) foreach (var k in ctrl) s.Add((k, true)); else s.Add((muunnin, false));
        s.AddRange([(nappain, false), (nappain, true)]);
        if (muunnin == 0) foreach (var k in ctrl) s.Add((k, false)); else if (!ctrl.Contains(muunnin)) s.Add((muunnin, true));
        foreach (var k in alhaalla) s.Add((k, false));
        return Natiivi.Laheta(s);
    }
    async Task Palauta(uint oma)
    {
        await Task.Delay(Palautus);
        if (merkki != oma) return;              // uudempi liitos hoitaa palautuksen
        var a = alkuperainen; alkuperainen = null;
        if (a != null && GetClipboardSequenceNumber() == oma) if (!await Aseta(a.Count > 0 ? Hiljaa(a) : a)) { await Task.Delay(1000); if (GetClipboardSequenceNumber() == oma) await Aseta(a); }      // muuten käyttäjä kopioi jo jotain uutta
    }
    /// <summary>Tavallinen kopiointi, joka saa näkyä leikepöydän historiassa.</summary>
    public Task<bool> Kopioi(string t) => Aseta(Teksti(t, false));

    static List<(uint, byte[])> Teksti(string t, bool hiljaa)
    {
        var l = new List<(uint, byte[])> { (13, System.Text.Encoding.Unicode.GetBytes(t.Replace("\r\n", "\n").Replace("\n", "\r\n") + "\0")) };
        return hiljaa ? Hiljaa(l) : l;
    }
    /// <summary>Leikepöydän historia (Win+V) ei tallenna sisältöä, jossa on nämä merkinnät.</summary>
    static List<(uint Muoto, byte[] Data)> Hiljaa(List<(uint Muoto, byte[] Data)> l) { foreach (var (m, k) in new[] { (eiSeurantaan, 1), (eiHistoriaan, 4), (eiPilveen, 4) }) if (l.All(x => x.Muoto != m)) l.Add((m, new byte[k])); return l; }

    // ---- leikepöytä suoraan, jotta kaikki muodot (myös kuvat ja tiedostot) palautuvat
    async Task<bool> Avaa() { for (var i = 0; i < 20; i++) { if (OpenClipboard(ikkuna.Handle)) return true; await Task.Delay(15); } return false; }
    /// <summary>null = leikepöytä oli varattu. Silloin sitä ei myöskään palauteta, jotta käyttäjän sisältö ei vaihdu tyhjään.</summary>
    async Task<List<(uint, byte[])>?> Lue()
    {
        var u = new List<(uint, byte[])>(); if (!await Avaa()) return null; long yht = 0; var alku = Environment.TickCount64;
        try
        {
            for (var m = EnumClipboardFormats(0); m != 0; m = EnumClipboardFormats(m))
            {
                if (m is 2 or 3 or 9 or 14 or (>= 0x80 and <= 0x8F) or (>= 0x200 and <= 0x3FF)) continue;     // kahvoja, ei muistia. Kuvasta tallentuu CF_DIB.
                if (m == oleOlio || m == oleTiedot) continue;               // viittaavat ohjelmaan, joka leikepöydän täytti
                if (Environment.TickCount64 - alku > 600) break;            // hidas ohjelma tuottaa muotoja vasta pyydettäessä: tärkeimmät ovat ensin
                var h = GetClipboardData(m); if (h == 0) continue;
                var koko = (long)GlobalSize(h); if (koko == 0 || (yht += koko) > 200_000_000) continue;
                var p = GlobalLock(h); if (p == 0) continue;
                try { var d = new byte[koko]; Marshal.Copy(p, d, 0, d.Length); u.Add((m, d)); } finally { GlobalUnlock(h); }
            }
        }
        finally { CloseClipboard(); }
        return u;
    }
    async Task<bool> Aseta(List<(uint Muoto, byte[] Data)> l)
    {
        if (!await Avaa()) return false;
        try
        {
            if (!EmptyClipboard()) return false;
            foreach (var (m, d) in l)
            {
                var h = GlobalAlloc(2, (nuint)Math.Max(d.Length, 1)); if (h == 0) return false;
                var p = GlobalLock(h); Marshal.Copy(d, 0, p, d.Length); GlobalUnlock(h);
                if (SetClipboardData(m, h) == 0) { GlobalFree(h); if (m == 13) return false; }
            }
            return true;
        }
        finally { CloseClipboard(); }
    }
    public void Dispose() => ikkuna.Dispose();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormatW(string n);
    [DllImport("user32.dll")] static extern bool OpenClipboard(nint i);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern uint EnumClipboardFormats(uint m);
    [DllImport("user32.dll")] static extern nint GetClipboardData(uint m);
    [DllImport("user32.dll")] static extern nint SetClipboardData(uint m, nint h);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("kernel32.dll")] static extern nint GlobalAlloc(uint l, nuint k);
    [DllImport("kernel32.dll")] static extern nint GlobalFree(nint h);
    [DllImport("kernel32.dll")] static extern nint GlobalLock(nint h);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint h);
    [DllImport("kernel32.dll")] static extern nuint GlobalSize(nint h);
}
