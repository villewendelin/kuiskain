using System.Runtime.InteropServices;
using Kuiskain.Ydin;

namespace Kuiskain;

/// <summary>Matalan tason näppäinkoukku omassa säikeessään, jotta sovelluksen muu työ ei hidasta näppäimistöä.</summary>
sealed class Nappainkoukku : IDisposable
{
    public readonly NappainLogiikka Logiikka = new(Natiivi.Alhaalla);
    readonly Natiivi.Koukku takaisin; readonly Thread saie; readonly ManualResetEventSlim valmis = new(); nint koukku; uint saieId;
    public bool Paalla => koukku != 0;

    /// <summary>Kaikki toiminnot siirretään käyttöliittymän säikeeseen, joten koukku palaa heti.</summary>
    public Nappainkoukku(Sanelija s, SynchronizationContext kayttoliittyma)
    {
        void P(Action a) => kayttoliittyma.Post(_ => a(), null);
        Logiikka.Alas = () => P(s.Alas); Logiikka.Ylos = k => P(() => s.Ylos(k)); Logiikka.Vaihda = () => P(s.Vaihda); Logiikka.Peru = () => P(s.Peru); Logiikka.Keskeyta = () => P(s.Pikanappain);
        Logiikka.Naamioi = () => ThreadPool.QueueUserWorkItem(_ => Natiivi.Naamioi());
        takaisin = Tapahtuma;
        saie = new(Aja) { IsBackground = true, Name = "Kuiskaimen näppäimet", Priority = ThreadPriority.Highest }; saie.Start(); valmis.Wait(3000);
        if (!Paalla) Loki.Kirjaa("näppäinkoukku ei käynnisty");
    }
    void Aja()
    {
        saieId = Natiivi.GetCurrentThreadId();
        koukku = Natiivi.SetWindowsHookExW(13, takaisin, Natiivi.GetModuleHandleW(null), 0);
        Natiivi.SetTimer(0, 0, 100, 0); valmis.Set(); var laskuri = 0;
        while (Natiivi.GetMessageW(out var v, 0, 0, 0) > 0)
        {
            if (v.Laji != 0x0113) { Natiivi.DispatchMessageW(ref v); continue; }
            Logiikka.Tarkista(Environment.TickCount64 & 0xFFFFFFFF); Natiivi.SeuraaKohdetta();
            // Windows voi poistaa koukun hiljaa, jos kone on ollut jumissa. Siksi se uusitaan minuutin välein, kun mitään ei ole kesken.
            if (++laskuri >= 600 && !Logiikka.Aanittaa) { laskuri = 0; var u = Natiivi.SetWindowsHookExW(13, takaisin, Natiivi.GetModuleHandleW(null), 0); if (u != 0) { Natiivi.UnhookWindowsHookEx(koukku); koukku = u; } }
        }
        Natiivi.UnhookWindowsHookEx(koukku); koukku = 0;
    }
    nint Tapahtuma(int koodi, nint w, nint l)
    {
        if (koodi == 0)
        {
            var n = Marshal.PtrToStructure<Natiivi.Nappainviesti>(l);
            if (n.Lisa != Natiivi.Tunnus && n.Vk != 0xE7 /* Unicode-syöte */)
            {
                // Skannauskoodin 0x200-bitti (AltGr:n keinotekoinen Ctrl) tulee mukana sellaisenaan.
                var niele = Logiikka.Kasittele((int)n.Vk, (int)n.Skannaus, w is 0x100 or 0x104, n.Aika);
                if (niele) return 1;
            }
        }
        return Natiivi.CallNextHookEx(koukku, koodi, w, l);
    }
    public void Dispose() { Natiivi.PostThreadMessageW(saieId, 0x12, 0, 0); saie.Join(1000); }
}
