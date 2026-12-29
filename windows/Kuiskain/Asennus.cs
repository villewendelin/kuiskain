using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Kuiskain;

/// <summary>Asennus käyttäjän omaan kansioon ilman järjestelmänvalvojan oikeuksia. Ladattu tiedosto asentaa itsensä, kun sen avaa.</summary>
static class Asennus
{
    const string Ajoavain = @"Software\Microsoft\Windows\CurrentVersion\Run", Hyvaksynnat = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", Poistoavain = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Kuiskain";
    public static string Kansio => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Kuiskain");
    public static string Kohde => Path.Combine(Kansio, "Kuiskain.exe");
    public static string Pikakuvake => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Kuiskain.lnk");
    public static bool OnAsennettuna => string.Equals(Path.GetFullPath(Environment.ProcessPath!), Path.GetFullPath(Kohde), StringComparison.OrdinalIgnoreCase);

    /// <summary>Sulkee käynnissä olevan Kuiskaimen ja odottaa, että se on ehtinyt loppua.</summary>
    public static bool SuljeKaynnissaOleva()
    {
        using (var l = new EventWaitHandle(false, EventResetMode.AutoReset, Ohjelma.LopetaTapahtuma)) for (var i = 0; i < 100; i++) { if (!Mutex.TryOpenExisting(Ohjelma.Lukko, out var m)) return true; m.Dispose(); l.Set(); Thread.Sleep(100); }
        return false;
    }
    public static void Asenna()
    {
        using var vuoro = new Mutex(false, @"Local\Kuiskain.Asennus"); try { vuoro.WaitOne(30_000); } catch (AbandonedMutexException) { }
        try
        {
            SuljeKaynnissaOleva(); Directory.CreateDirectory(Kansio); var uusi = Kohde + ".uusi";
            using (var s = new FileStream(Environment.ProcessPath!, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) using (var k = File.Create(uusi)) s.CopyTo(k);
            for (var i = 0; ; i++) try { File.Move(uusi, Kohde, true); break; } catch (Exception e) when (i < 20 && e is IOException or UnauthorizedAccessException && i < 20) { Thread.Sleep(250); }
            TeePikakuvake();
            using var r = Registry.CurrentUser.CreateSubKey(Poistoavain);
            foreach (var (n, a) in new[] { ("DisplayName", "Kuiskain"), ("DisplayVersion", Sovellus.Versio), ("Publisher", "Ville Wendelin"), ("DisplayIcon", Kohde), ("InstallLocation", Kansio), ("UninstallString", $"\"{Kohde}\" --poista"), ("URLInfoAbout", "https://github.com/villewendelin/kuiskain") }) r.SetValue(n, a);
            r.SetValue("NoModify", 1); r.SetValue("NoRepair", 1); r.SetValue("EstimatedSize", (int)(new FileInfo(Kohde).Length / 1024));
        }
        finally { try { vuoro.ReleaseMutex(); } catch (ApplicationException) { } }
    }
    public static void KaynnistaAsennettu(string valitsin) => Process.Start(new ProcessStartInfo(Kohde, valitsin) { UseShellExecute = false, WorkingDirectory = Kansio })?.Dispose();

    /// <summary>Poistaa ohjelman. Tiedot poistuvat vain, jos käyttäjä valitsi sen. Iso malli poistuu aina, koska sen voi ladata uudelleen.</summary>
    public static void Poista(bool tiedot)
    {
        static void Yrita(Action a) { try { a(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Loki.Kirjaa("poisto: " + e.GetType().Name); } }
        Kirjautuessa = false; Yrita(() => Registry.CurrentUser.DeleteSubKeyTree(Poistoavain, false)); Yrita(() => File.Delete(Pikakuvake));
        foreach (var u in new[] { Polut.Malli, Polut.Malli + ".kesken" }) Yrita(() => File.Delete(u));
        if (tiedot)
        {
            foreach (var u in Directory.GetFiles(Polut.Aanet).Concat([Polut.Asetukset, Polut.Sanasto, Polut.Sanasto + ".rikki", Polut.Historia, Polut.Avain, Polut.LokiTiedosto])) Yrita(() => File.Delete(u));
            var a = Polut.Aanet; if (!Directory.EnumerateFileSystemEntries(a).Any()) Yrita(() => Directory.Delete(a)); if (!Directory.EnumerateFileSystemEntries(Polut.Juuri).Any()) Yrita(() => Directory.Delete(Polut.Juuri));
        }
        if (!OnAsennettuna) { if (Directory.Exists(Kansio)) Yrita(() => Directory.Delete(Kansio, true)); return; }
        // Käynnissä oleva ohjelma ei voi poistaa omaa tiedostoaan, joten Windowsin komentotulkki tekee sen hetken päästä.
        var purku = Path.GetDirectoryName(AppContext.BaseDirectory.TrimEnd('\\'))!; var k = $"rmdir /s /q \"{Kansio}\""; if (purku.EndsWith(@"\.net\Kuiskain", StringComparison.OrdinalIgnoreCase)) k += $" & rmdir /s /q \"{purku}\"";
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/d /c ping -n 4 127.0.0.1 >nul & {k}") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory })?.Dispose();
    }

    /// <summary>Käynnistys kirjautuessa. Ottaa huomioon myös sen, jos käyttäjä on estänyt käynnistyksen Windowsin Startup apps -asetuksista.</summary>
    public static bool Kirjautuessa
    {
        get { using var r = Registry.CurrentUser.OpenSubKey(Ajoavain); using var h = Registry.CurrentUser.OpenSubKey(Hyvaksynnat); return r?.GetValue("Kuiskain") != null && !(h?.GetValue("Kuiskain") is byte[] { Length: > 0 } b && (b[0] & 1) == 1); }
        set
        {
            using var r = Registry.CurrentUser.CreateSubKey(Ajoavain); using var h = Registry.CurrentUser.OpenSubKey(Hyvaksynnat, true); h?.DeleteValue("Kuiskain", false);
            if (value) r.SetValue("Kuiskain", $"\"{(File.Exists(Kohde) ? Kohde : Environment.ProcessPath)}\" --hiljaa"); else r.DeleteValue("Kuiskain", false);
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class Linkki { }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface ILinkki
    {
        void GetPath(nint a, int b, nint c, uint d); void GetIDList(out nint a); void SetIDList(nint a); void GetDescription(nint a, int b);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s); void GetWorkingDirectory(nint a, int b); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetArguments(nint a, int b); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s); void GetHotkey(out ushort a); void SetHotkey(ushort a); void GetShowCmd(out int a); void SetShowCmd(int a);
        void GetIconLocation(nint a, int b, out int c); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i); void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint a); void Resolve(nint a, uint b); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }
    static void TeePikakuvake()
    {
        var l = (ILinkki)new Linkki(); l.SetPath(Kohde); l.SetWorkingDirectory(Kansio); l.SetIconLocation(Kohde, 0); l.SetDescription("Kuiskain");
        ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Save(Pikakuvake, true); Marshal.FinalReleaseComObject(l);
    }
}
