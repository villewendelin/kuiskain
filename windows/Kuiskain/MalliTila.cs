using System.Net.Http;

namespace Kuiskain;

enum MallinVaihe { Ei, Lataa, Tarkistaa, Valmis, Virhe }

/// <summary>Oman koneen mallin lataus. Samaa tilaa näyttävät käyttöönotto ja asetukset.</summary>
sealed class MalliTila(Action muuttui, Action vapauta)
{
    CancellationTokenSource? peru;
    public MallinVaihe Vaihe { get; private set; } = File.Exists(Polut.Malli) ? MallinVaihe.Valmis : MallinVaihe.Ei;
    public double Osuus { get; private set; } public string Viesti { get; private set; } = "";
    public void Aseta(MallinVaihe v, double o = 0, string viesti = "") { Vaihe = v; Osuus = o; Viesti = viesti; muuttui(); }

    public async void Aloita()
    {
        if (Vaihe is MallinVaihe.Lataa or MallinVaihe.Tarkistaa) return;
        if (!System.Runtime.Intrinsics.X86.Avx2.IsSupported) { Aseta(MallinVaihe.Virhe, 0, Tekstit.Nyt["virheSuoritinEiRiita"]); return; }     // selviää ennen latausta
        var p = peru = new(); Aseta(MallinVaihe.Lataa);
        var e = new Progress<double>(o => { if (peru == p && Vaihe == MallinVaihe.Lataa) Aseta(o >= 0.99 ? MallinVaihe.Tarkistaa : MallinVaihe.Lataa, o); });
        try { await Task.Run(() => MalliLataus.Lataa(Polut.Malli, e, p.Token)); peru = null; Aseta(MallinVaihe.Valmis, 1); }
        catch (OperationCanceledException) { peru = null; Aseta(MallinVaihe.Ei); }
        catch (Exception x) { peru = null; Loki.Kirjaa("mallin lataus: " + x.GetType().Name); Aseta(MallinVaihe.Virhe, 0, Tekstit.Nyt[x is IOException { Message: "levytila" } ? "latausTila" : "latausVirhe"]); }
    }
    public void Keskeyta() => peru?.Cancel();
    public void Poista()
    {
        vapauta();
        try { File.Delete(Polut.Malli); File.Delete(Polut.Malli + ".kesken"); Aseta(MallinVaihe.Ei); } catch (IOException e) { Loki.Kirjaa("mallin poisto: " + e.GetType().Name); }
    }
}
