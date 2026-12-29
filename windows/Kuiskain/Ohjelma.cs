namespace Kuiskain;

static class Ohjelma
{
    public const string Lukko = @"Local\Kuiskain.Kaynnissa", NaytaTapahtuma = @"Local\Kuiskain.Nayta", LopetaTapahtuma = @"Local\Kuiskain.Lopeta";

    [STAThread]
    static int Main(string[] v)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Loki.Kirjaa("kaatui: " + e.ExceptionObject.GetType().Name + " " + (e.ExceptionObject as Exception)?.StackTrace?.Split('\n').FirstOrDefault()?.Trim());
        TaskScheduler.UnobservedTaskException += (_, e) => { Loki.Kirjaa("taustavirhe: " + e.Exception.InnerException?.GetType().Name); e.SetObserved(); };
        switch (v.FirstOrDefault())
        {
            case "--kuvat": return Testaus.Kuvat.Aja(v[1]);
            case "--itsetesti": return Testaus.Itsetesti.Aja(v.ElementAtOrDefault(1));
            case "--mallitesti": return Testaus.Itsetesti.Malli(v[1], v[2], v[3]);
            case "--asennustesti": return Testaus.Itsetesti.Asennustesti(v.ElementAtOrDefault(1));
            case "--poista":
                var p = new Sovellus(); p.Startup += (_, _) => { p.KysyPoisto(true); p.Shutdown(); }; return p.Run();
        }
        // KUISKAIN_KANSIO on kehittäjän käyttöön: ohjelma ajetaan siitä, missä se on.
        string? virhe = null;
        if (!Asennus.OnAsennettuna && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("KUISKAIN_KANSIO")))
            try { Asennus.Asenna(); Asennus.KaynnistaAsennettu("--asennettu"); return 0; }
            catch (Exception e) { Loki.Kirjaa($"asennus: {e.GetType().Name} 0x{e.HResult:X8}"); virhe = "asennusVirhe"; }

        using var nayta = new EventWaitHandle(false, EventResetMode.AutoReset, NaytaTapahtuma); using var lopeta = new EventWaitHandle(false, EventResetMode.AutoReset, LopetaTapahtuma);
        using var lukko = new Mutex(true, Lukko, out var eka);
        var hiljaa = v.Contains("--hiljaa");
        if (!eka) { if (!hiljaa) nayta.Set(); return 0; }
        lopeta.Reset();
        var s = new Sovellus();
        s.Startup += (_, _) => { s.Kaynnista(hiljaa); if (virhe != null) Kysymys.Kysy("Kuiskain", Tekstit.Nyt[virhe], "OK", omistaja: s.Paaikkuna, peru: false); };
        ThreadPool.RegisterWaitForSingleObject(nayta, (_, _) => s.Dispatcher.BeginInvoke(() => s.Avaa(Sivu.Sanelut)), null, -1, false);
        ThreadPool.RegisterWaitForSingleObject(lopeta, (_, _) => s.Dispatcher.BeginInvoke(s.Lopeta), null, -1, false);
        s.SessionEnding += (_, _) => { if (s.S.Aanittaa) s.S.Lopeta(liita: false); };
        return s.Run();
    }
}
