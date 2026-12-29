namespace Kuiskain.Ydin;

/// <summary>Windowsin virtuaalinäppäinkoodit, joita sanelu tarvitsee.</summary>
public static class Nappaimet
{
    public const int Ei = 0, HiiriVasen = 0x01, CapsLock = 0x14, Esc = 0x1B, Valilyonti = 0x20, VasenWin = 0x5B, OikeaWin = 0x5C, F1 = 0x70, F24 = 0x87,
        VasenShift = 0xA0, OikeaShift = 0xA1, VasenCtrl = 0xA2, OikeaCtrl = 0xA3, VasenAlt = 0xA4, OikeaAlt = 0xA5;
    /// <summary>AltGr tuottaa ensin keinotekoisen vasemman Ctrl:n, jonka tunnistaa tästä skannauskoodista.</summary>
    public const int AltGrinCtrl = 0x21D;

    public static readonly int[] Pitovalinnat = [OikeaCtrl, OikeaAlt, VasenCtrl, OikeaShift, CapsLock, .. Enumerable.Range(F1, 12), Ei];

    public static bool OnMuunnin(int vk) => vk is >= VasenShift and <= OikeaAlt or VasenWin or OikeaWin or 0x10 or 0x11 or 0x12;
    public static bool OnFunktio(int vk) => vk is >= F1 and <= F24;
    /// <summary>Näillä on oma tehtävänsä (Caps Lock, F1 = ohje), joten ne eivät saa mennä muille ohjelmille, kun niillä sanellaan.</summary>
    public static bool Niellaan(int vk) => vk == CapsLock || OnFunktio(vk);

    /// <summary>Kelpaako yhdistelmä pikanäppäimeksi? Tavalliset yhdistelmät (Ctrl+V, AltGr+2) eivät kelpaa, koska ne lakkaisivat toimimasta muualla.</summary>
    public static bool KelpaaPikanappaimeksi(Muunnin m, int vk)
    {
        if (OnFunktio(vk)) return !(vk == F1 + 3 && m.HasFlag(Muunnin.Alt));                     // Alt+F4 sulkee ikkunan
        var ctrl = m.HasFlag(Muunnin.Ctrl); var alt = m.HasFlag(Muunnin.Alt); var win = m.HasFlag(Muunnin.Win);
        if (vk == Valilyonti && (ctrl || alt)) return true;
        return (ctrl && alt || ctrl && win || alt && win) && vk is (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A);
    }

    /// <summary>Näppäimen nimi pikanäppäimessä. Pitonäppäinten nimet tulevat käännöksistä (Tekstit.Pitonimi).</summary>
    public static string Nimi(int vk) => vk switch
    {
        Valilyonti => "␣", 0x0D => "Enter", 0x09 => "Tab", 0x08 => "Backspace", 0x2D => "Insert", 0x2E => "Delete", 0x24 => "Home", 0x23 => "End", 0x21 => "Page Up", 0x22 => "Page Down",
        0x25 => "←", 0x26 => "↑", 0x27 => "→", 0x28 => "↓", 0x13 => "Pause", 0x91 => "Scroll Lock", 0xDC => "§", 0xBC => ",", 0xBE => ".", 0xBD => "-", 0xBB => "+", CapsLock => "Caps Lock",
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x60 and <= 0x69 => "Num " + (vk - 0x60),
        >= F1 and <= F24 => "F" + (vk - F1 + 1),
        _ => $"0x{vk:X2}"
    };
}

/// <summary>Päättää näppäintapahtumista, milloin sanelu alkaa ja loppuu. Ei riipu Windowsista, joten kaikki tilanteet voi testata.
/// Kasittele palauttaa true, kun näppäin ei saa mennä muille ohjelmille.</summary>
public sealed class NappainLogiikka(Func<int, bool> onPainettu)
{
    public Action? Alas, Vaihda, Peru, Keskeyta;
    public Action<double>? Ylos;
    /// <summary>Alt tai Win irtoaa pian: ohjelma lähettää väliin tyhjän näppäimen, ettei valikko tai Käynnistä-valikko aukea.</summary>
    public Action? Naamioi;
    public int Pito = Nappaimet.OikeaCtrl;
    public Yhdistelma? Pika;
    public bool Aanittaa;                       // Esc varataan vain äänityksen ajaksi

    readonly Lock lukko = new();
    long? painettu; int nielty; int irti; bool altGr, lopetti;
    Action<Yhdistelma?>? tallennus;

    /// <summary>Seuraava yhdistelmä menee asetukseen eikä muualle. Esc peruu (null).</summary>
    public bool Tallentaa { get { lock (lukko) return tallennus != null; } }
    public void Tallenna(Action<Yhdistelma?>? valmis) { lock (lukko) { tallennus = valmis; painettu = null; pidossa = false; } }

    Muunnin Muuntimet()
    {
        bool P(int a, int b) => onPainettu(a) || onPainettu(b);
        var m = Muunnin.Ei;
        if (P(Nappaimet.VasenCtrl, Nappaimet.OikeaCtrl)) m |= Muunnin.Ctrl;
        if (P(Nappaimet.VasenAlt, Nappaimet.OikeaAlt)) m |= Muunnin.Alt;
        if (P(Nappaimet.VasenShift, Nappaimet.OikeaShift)) m |= Muunnin.Shift;
        if (P(Nappaimet.VasenWin, Nappaimet.OikeaWin)) m |= Muunnin.Win;
        return m;
    }
    bool MuitaMuuntimia()
    {
        foreach (var k in (int[])[Nappaimet.VasenShift, Nappaimet.OikeaShift, Nappaimet.VasenCtrl, Nappaimet.OikeaCtrl, Nappaimet.VasenAlt, Nappaimet.OikeaAlt, Nappaimet.VasenWin, Nappaimet.OikeaWin])
            if (k != Pito && !(Pito == Nappaimet.OikeaAlt && k == Nappaimet.VasenCtrl) && onPainettu(k)) return true;
        return false;
    }

    public bool Kasittele(int vk, int skannaus, bool alas, long aika)
    {
        lock (lukko)
        {
            var keinoCtrl = vk == Nappaimet.VasenCtrl && skannaus == Nappaimet.AltGrinCtrl;
            if (keinoCtrl) altGr = alas;
            if (nielty == vk) { if (!alas) nielty = 0; return true; }          // toisto ja irrotus samasta näppäimestä, jonka painallus jo otettiin
            if (tallennus is { } t)
            {
                if (Nappaimet.OnMuunnin(vk)) return false;
                if (!alas) return false;
                var m = Muuntimet();
                if (vk == Nappaimet.Esc && m == Muunnin.Ei) { tallennus = null; nielty = vk; t(null); return true; }
                if (altGr || !Nappaimet.KelpaaPikanappaimeksi(m, vk)) return !(vk == 0x09 || m.HasFlag(Muunnin.Win));       // ei kelpaa, mutta ikkunaa voi silti vaihtaa (Alt+Tab)
                tallennus = null; nielty = vk; if (m.HasFlag(Muunnin.Alt) || m.HasFlag(Muunnin.Win)) Naamioi?.Invoke();
                t(new(m, vk)); return true;
            }
            if (vk == Nappaimet.Esc && alas && Aanittaa) { painettu = null; nielty = vk; Peru?.Invoke(); return true; }
            if (Pito != Nappaimet.Ei && vk == Pito && !keinoCtrl)
            {
                if (alas)
                {
                    if (painettu == null && nielty == 0 && !pidossa)
                    {
                        pidossa = true; lopetti = false;
                        if (!MuitaMuuntimia()) { painettu = aika; irti = 0; lopetti = Aanittaa; if (vk is Nappaimet.OikeaAlt) Naamioi?.Invoke(); Alas?.Invoke(); }
                    }
                }
                else { pidossa = false; Vapauta(aika); }
                return Nappaimet.Niellaan(vk);
            }
            if (alas && painettu is { } p && aika - p < 1000 && !keinoCtrl) { painettu = null; Keskeyta?.Invoke(); }     // näppäin oli osa pikanäppäintä, esim. Ctrl+C
            if (alas && !altGr && Pika is { } y && vk == y.Nappain && Muuntimet() == y.Muuntimet)
            {
                if (painettu != null) { painettu = null; Keskeyta?.Invoke(); }       // pitonäppäin on osa pikanäppäintä: pidon aloittama sanelu hylätään ensin
                nielty = vk; if ((y.Muuntimet & (Muunnin.Alt | Muunnin.Win)) != 0) Naamioi?.Invoke();
                // Yksi painallus tekee yhden asian: jos pitonäppäin jo lopetti sanelun, pikanäppäin ei aloita uutta.
                if (pidossa && lopetti) lopetti = false; else Vaihda?.Invoke();
                return true;
            }
            return false;
        }
    }
    bool pidossa;           // estää näppäintoiston aloittamasta uutta sanelua keskeytyksen jälkeen
    void Vapauta(long aika) { if (painettu is { } p) { painettu = null; Ylos?.Invoke((aika - p) / 1000.0); } }

    /// <summary>Kutsutaan noin 10 kertaa sekunnissa: huomaa hiiren painalluksen (Ctrl+napsautus) ja irrotuksen, joka jäi kuulematta (esim. lukitusnäyttö).</summary>
    public void Tarkista(long aika)
    {
        lock (lukko)
        {
            if (Nappaimet.Niellaan(Pito) || Pito == Nappaimet.Ei) return;
            if (onPainettu(Pito)) irti = 0;
            else if (pidossa && ++irti >= 2) { pidossa = false; Vapauta(aika); return; }
            if (painettu is { } p && aika - p < 1000 && onPainettu(Nappaimet.HiiriVasen)) { painettu = null; Keskeyta?.Invoke(); }
        }
    }
}
