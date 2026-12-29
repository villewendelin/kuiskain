using System.Runtime.InteropServices;

namespace Kuiskain;

/// <summary>Windowsin rajapintakutsut yhdessä paikassa.</summary>
static class Natiivi
{
    /// <summary>Omat näppäintapahtumat tunnistetaan tästä ("SNLU"), jotta koukku ohittaa ne.</summary>
    public const nint Tunnus = 0x534E4C55;

    [StructLayout(LayoutKind.Sequential)] public struct Nappainviesti { public uint Vk, Skannaus, Liput, Aika; public nint Lisa; }
    [StructLayout(LayoutKind.Sequential)] public struct Viesti { public nint Ikkuna; public uint Laji; public nint W, L; public uint Aika; public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct NapSyote { public ushort Vk, Skannaus; public uint Liput, Aika; public nint Lisa; }
    [StructLayout(LayoutKind.Sequential)] struct HiiriSyote { public int X, Y; public uint Tieto, Liput, Aika; public nint Lisa; }
    [StructLayout(LayoutKind.Explicit)] struct Liitto { [FieldOffset(0)] public HiiriSyote Hiiri; [FieldOffset(0)] public NapSyote Nap; }
    [StructLayout(LayoutKind.Sequential)] struct Syote { public uint Laji; public Liitto U; }
    [StructLayout(LayoutKind.Sequential)] public struct Piste { public int X, Y; }

    public delegate nint Koukku(int koodi, nint w, nint l);
    [DllImport("user32.dll", SetLastError = true)] public static extern nint SetWindowsHookExW(int laji, Koukku k, nint moduuli, uint saie);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(nint k);
    [DllImport("user32.dll")] public static extern nint CallNextHookEx(nint k, int koodi, nint w, nint l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern nint GetModuleHandleW(string? n);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern int GetMessageW(out Viesti v, nint ikkuna, uint a, uint b);
    [DllImport("user32.dll")] public static extern nint DispatchMessageW(ref Viesti v);
    [DllImport("user32.dll")] public static extern bool PostThreadMessageW(uint saie, uint viesti, nint w, nint l);
    [DllImport("user32.dll")] public static extern nuint SetTimer(nint ikkuna, nuint id, uint ms, nint f);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, Syote[] s, int koko);
    [DllImport("user32.dll")] static extern uint MapVirtualKeyW(uint k, uint laji);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint ikkuna);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint ikkuna, out uint prosessi);
    [DllImport("user32.dll")] public static extern nint GetWindowLongPtrW(nint ikkuna, int i);
    [DllImport("user32.dll")] public static extern nint SetWindowLongPtrW(nint ikkuna, int i, nint arvo);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Piste p);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint i, nint jalkeen, int x, int y, int l, int k, uint liput);

    public static bool Alhaalla(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    static Syote Nap(int vk, bool ylos, nint lisa)
    {
        var laaja = vk is Ydin.Nappaimet.OikeaCtrl or Ydin.Nappaimet.OikeaAlt or Ydin.Nappaimet.VasenWin or Ydin.Nappaimet.OikeaWin or (>= 0x21 and <= 0x2E);
        return new() { Laji = 1, U = new() { Nap = new() { Vk = (ushort)vk, Skannaus = (ushort)MapVirtualKeyW((uint)vk, 0), Liput = (ylos ? 2u : 0) | (laaja ? 1u : 0), Lisa = lisa } } };
    }
    /// <summary>Lähettää näppäimet yhtenä katkeamattomana sarjana. Palauttaa false, jos Windows ei ottanut niitä vastaan.</summary>
    public static bool Laheta(IEnumerable<(int Vk, bool Ylos)> n, nint lisa = Tunnus)
    {
        var s = n.Select(x => Nap(x.Vk, x.Ylos, lisa)).ToArray();
        return SendInput((uint)s.Length, s, Marshal.SizeOf<Syote>()) == s.Length;
    }
    /// <summary>Tyhjä näppäin, jota mikään ohjelma ei käytä. Estää Alt- ja Win-näppäimen irrotusta avaamasta valikkoa.</summary>
    public static void Naamioi() => Laheta([(0xE8, false), (0xE8, true)]);

    // ---- pienen ikkunan tyyli ja paikka
    [DllImport("user32.dll")] static extern nint MonitorFromPoint(Piste p, uint liput);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(nint naytto, int laji, out uint x, out uint y);
    /// <summary>Näytön skaalaus kohdassa x, y (1,5 = 150 %).</summary>
    public static double Skaala(int x, int y) => GetDpiForMonitor(MonitorFromPoint(new() { X = x, Y = y }, 2), 0, out var d, out _) == 0 && d > 0 ? d / 96.0 : 1;
    public static void EiFokusta(nint ikkuna) => SetWindowLongPtrW(ikkuna, -20, GetWindowLongPtrW(ikkuna, -20) | 0x08000000 /* NOACTIVATE */ | 0x80 /* TOOLWINDOW */);

    // ---- järjestelmänvalvojana ajettu ohjelma ei ota vastaan tavallisen ohjelman näppäilyjä
    [DllImport("kernel32.dll")] static extern nint OpenProcess(uint oikeus, bool peri, uint id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint k);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(nint p, uint oikeus, out nint t);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(nint t, int laji, nint tieto, int koko, out int tarve);
    [DllImport("advapi32.dll")] static extern nint GetSidSubAuthority(nint sid, uint i);
    [DllImport("advapi32.dll")] static extern nint GetSidSubAuthorityCount(nint sid);

    static int? Taso(uint prosessi)
    {
        var p = OpenProcess(0x1000, false, prosessi); if (p == 0) return null;
        try
        {
            if (!OpenProcessToken(p, 8, out var t)) return null;
            try
            {
                GetTokenInformation(t, 25, 0, 0, out var koko); if (koko <= 0) return null;
                var m = Marshal.AllocHGlobal(koko);
                try { if (!GetTokenInformation(t, 25, m, koko, out _)) return null; var sid = Marshal.ReadIntPtr(m); return Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)(Marshal.ReadByte(GetSidSubAuthorityCount(sid)) - 1))); }
                finally { Marshal.FreeHGlobal(m); }
            }
            finally { CloseHandle(t); }
        }
        finally { CloseHandle(p); }
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint ikkuna, char[] n, int koko);
    /// <summary>Ohjelma, johon käyttäjä viimeksi kirjoitti. Tarvitaan, kun sanelu aloitetaan ilmaisinalueen valikosta, joka vie kohdistuksen.</summary>
    public static nint ViimeisinKohde { get; private set; }
    public static void SeuraaKohdetta()
    {
        var i = GetForegroundWindow(); if (i == 0 || i == ViimeisinKohde) return;
        GetWindowThreadProcessId(i, out var p); if (p == (uint)Environment.ProcessId) return;
        if (!OnTehtavapalkki(i)) ViimeisinKohde = i;
    }
    static bool OnTehtavapalkki(nint i)
    {
        var n = new char[80]; var l = GetClassNameW(i, n, n.Length);
        return new string(n, 0, l) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland" or "XamlExplorerHostIslandWindow";
    }
    /// <summary>Etualalla olevan ohjelman prosessi. 0, kun etualalla on tehtäväpalkki tai Kuiskain itse.</summary>
    public static uint Kohdeohjelma()
    {
        var i = GetForegroundWindow(); if (i == 0 || OnTehtavapalkki(i)) return 0;
        GetWindowThreadProcessId(i, out var p); return p == (uint)Environment.ProcessId ? 0 : p;
    }
    /// <summary>true, kun etualalla olevaan ohjelmaan ei voi liittää tekstiä.</summary>
    public static bool EtualaSuojattu()
    {
        var i = GetForegroundWindow(); if (i == 0) return false;
        GetWindowThreadProcessId(i, out var p); if (p == 0 || p == (uint)Environment.ProcessId) return false;
        var oma = Taso((uint)Environment.ProcessId); var muu = Taso(p);
        return oma != null && (muu == null || muu > oma);
    }
}
