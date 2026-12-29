using System.Security.Cryptography;
using System.Text;
using Kuiskain.Ydin;

namespace Kuiskain;

/// <summary>Avain salataan Windowsin DPAPI:lla: sen avaa vain sama käyttäjä samalla koneella.</summary>
sealed class Avainsailo : IAvainsailo
{
    static readonly byte[] suola = "Kuiskain/elevenlabs"u8.ToArray(); string? muistissa; bool luettu;
    public string? Lue()
    {
        if (luettu) return muistissa;
        luettu = true;
        try { if (File.Exists(Polut.Avain)) muistissa = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Polut.Avain), suola, DataProtectionScope.CurrentUser)); }
        catch (Exception e) { Loki.Kirjaa("avain ei aukea: " + e.GetType().Name); }
        return muistissa;
    }
    public bool Tallenna(string avain)
    {
        if (AvainMuoto.Siisti(avain) is not { } a) return false;
        try { Polut.Kirjoita(Polut.Avain, ProtectedData.Protect(Encoding.UTF8.GetBytes(a), suola, DataProtectionScope.CurrentUser)); muistissa = a; luettu = true; return true; }
        catch (Exception e) { Loki.Kirjaa("avaimen tallennus: " + e.GetType().Name); return false; }
    }
    public void Poista() { muistissa = null; luettu = true; try { File.Delete(Polut.Avain); } catch (IOException) { } }
}
