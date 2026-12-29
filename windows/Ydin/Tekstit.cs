using System.Globalization;

namespace Kuiskain.Ydin;

/// <summary>Kaikki käyttäjälle näkyvät tekstit. Avain -> (suomi, englanti). {0} on pitonäppäin tai muu arvo.</summary>
public sealed class Tekstit(bool suomi)
{
    public static Tekstit Nyt { get; private set; } = new(OnSuomi("auto"));
    public bool Suomi => suomi;
    public static void Valitse(string kayttoliittyma) => Nyt = new(OnSuomi(kayttoliittyma));
    static bool OnSuomi(string k) => k == "fi" || (k != "en" && CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "fi") || (k != "en" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fi");

    public string this[string avain] => T.TryGetValue(avain, out var x) ? (suomi ? x.Fi : x.En) : avain;
    public string M(string avain, params object[] a) => string.Format(CultureInfo.InvariantCulture, this[avain], a);

    public string Virhe(VirheLaji v) => this["virhe" + v];
    public string Varalla(VirheLaji v) => v switch { VirheLaji.EiAvainta => this["varallaAvain"], VirheLaji.AvainEiKelpaa => this["varallaAvainEiKelpaa"], VirheLaji.KiintioLoppui => this["varallaKiintio"], _ => this["varallaVerkko"] };
    public string Pitonimi(int vk) => vk switch
    {
        Nappaimet.Ei => this["nEi"], Nappaimet.OikeaCtrl => this["nOikeaCtrl"], Nappaimet.VasenCtrl => this["nVasenCtrl"], Nappaimet.OikeaAlt => this["nOikeaAlt"], Nappaimet.OikeaShift => this["nOikeaShift"], _ => Nappaimet.Nimi(vk)
    };
    /// <summary>Näppäin lauseen sisällä: "Pidä oikeaa Ctrl-näppäintä pohjassa".</summary>
    string Lauseessa(int vk) => vk switch
    {
        Nappaimet.OikeaCtrl => this["lOikeaCtrl"], Nappaimet.VasenCtrl => this["lVasenCtrl"], Nappaimet.OikeaAlt => this["lOikeaAlt"], Nappaimet.OikeaShift => this["lOikeaShift"], _ => M("lMuu", Nappaimet.Nimi(vk))
    };
    /// <summary>Lyhyt ohje sen mukaan, mitä näppäimiä käytössä on.</summary>
    public string Ohje(AsetusTiedot a) => a.Pitonappain != Nappaimet.Ei ? M("ohjePito", Lauseessa(a.Pitonappain)) : a.Pikanappain is { } p ? M("ohjePika", p) : this["ohjeEiNappainta"];

    public static readonly Dictionary<string, (string Fi, string En)> T = new()
    {
        // näppäimet
        ["nEi"] = ("Ei mitään", "None"), ["nOikeaCtrl"] = ("Oikea Ctrl", "Right Ctrl"), ["nVasenCtrl"] = ("Vasen Ctrl", "Left Ctrl"), ["nOikeaAlt"] = ("Oikea Alt (AltGr)", "Right Alt (AltGr)"), ["nOikeaShift"] = ("Oikea Shift", "Right Shift"),
        ["lOikeaCtrl"] = ("oikeaa Ctrl-näppäintä", "the right Ctrl key"), ["lVasenCtrl"] = ("vasenta Ctrl-näppäintä", "the left Ctrl key"), ["lOikeaAlt"] = ("oikeaa Alt-näppäintä (AltGr)", "the right Alt key (AltGr)"), ["lOikeaShift"] = ("oikeaa Shift-näppäintä", "the right Shift key"), ["lMuu"] = ("{0}-näppäintä", "the {0} key"),
        ["ohjePito"] = ("Pidä {0} pohjassa ja puhu.", "Hold {0} and speak."), ["ohjePika"] = ("Paina {0} ja puhu. Lopeta painamalla uudelleen.", "Press {0} and speak. Press again to stop."), ["ohjeEiNappainta"] = ("Valitse näppäin asetuksista.", "Choose a key in Settings."),

        // sivut ja yleiset
        ["sanelut"] = ("Sanelut", "Dictations"), ["sanasto"] = ("Sanasto", "Vocabulary"), ["asetukset"] = ("Asetukset", "Settings"),
        ["tallenna"] = ("Tallenna", "Save"), ["peru"] = ("Peru", "Cancel"), ["lisaa"] = ("Lisää", "Add"), ["poista"] = ("Poista", "Delete"), ["tyhjenna"] = ("Tyhjennä", "Clear"), ["valmisNappi"] = ("Valmis", "Done"), ["jatka"] = ("Jatka", "Continue"), ["takaisin"] = ("Takaisin", "Back"),

        // käyttöönotto
        ["tervetuloa"] = ("Tervetuloa Kuiskaimeen", "Welcome to Kuiskain"),
        ["tervetuloaSelite"] = ("Puhu, ja teksti ilmestyy kursorin kohtaan. Kokeillaan ensin mikrofonia.", "Speak, and the text appears at your cursor. Let's test your microphone first."),
        ["vMikki"] = ("Mikrofoni", "Microphone"), ["vMikkiSelite"] = ("Sano jotain. Palkin pitää liikkua, kun puhut.", "Say something. The bar should move when you speak."),
        ["vMikkiPuuttuu"] = ("Mikrofonia ei löydy. Kytke mikrofoni tai kuulokkeet.", "No microphone found. Connect a microphone or headphones."), ["vMikkiOk"] = ("Mikrofoni toimii.", "Your microphone works."), ["vMikkiEsto"] = ("Windows ei anna Kuiskaimen kuulla mikrofonia. Laita päälle kohdat Microphone access ja Let desktop apps access your microphone.", "Windows is blocking the microphone. Turn on Microphone access and Let desktop apps access your microphone."),
        ["avaaMikkiasetus"] = ("Avaa Windowsin asetus", "Open Windows settings"),
        ["vTunnistus"] = ("Miten puhe muutetaan tekstiksi?", "How should speech become text?"), ["vTunnistusSelite"] = ("Voit vaihtaa tämän myöhemmin asetuksista.", "You can change this later in Settings."),
        ["tapaPilvi"] = ("Nopein ja tarkin", "Fastest and most accurate"), ["tapaPilviSelite"] = ("Teksti tulee lähes heti. Tarvitset oman ElevenLabs-avaimen, ja ääni ja sanasto lähtevät ElevenLabsiin.", "Text appears almost instantly. You need your own ElevenLabs key, and your audio and vocabulary are sent to ElevenLabs."),
        ["tapaOma"] = ("Ilman avainta, omalla koneella", "No key, on this computer"), ["tapaOmaSelite"] = ("Ilmainen, ja ääni ei lähde koneeltasi. Hidas: lyhytkin lause voi kestää monta sekuntia. Tekee enemmän virheitä. Lataus {0}.", "Free, and your audio never leaves this computer. Slow: even a short sentence can take many seconds. Less accurate. Download {0}."),
        ["avainVihje"] = ("Liitä avain", "Paste your key"), ["teeAvain"] = ("Avaa avainsivu", "Open API keys page"),
       
        ["avainMuoto"] = ("Tämä ei näytä avaimelta. Kopioi se uudelleen.", "This does not look like a key. Copy it again."),
        ["avainTallessa"] = ("Avain on tallessa", "Key saved"), ["poistaAvain"] = ("Poista avain", "Remove key"),
        ["lataaMalli"] = ("Lataa malli", "Download model"), ["tarkistetaan"] = ("Tarkistetaan…", "Checking…"), ["malliOk"] = ("Malli on ladattu", "Model downloaded"),
        ["latausVirhe"] = ("Lataus katkesi. Jatka painamalla uudelleen.", "Download interrupted. Press again to continue."), ["latausTila"] = ("Levyllä ei ole tilaa. Vapauta noin 1 Gt ja yritä uudelleen.", "Not enough disk space. Free up about 1 GB and try again."), ["poistaMalli"] = ("Poista malli", "Remove model"),
        ["vKokeilu"] = ("Kokeile", "Try it"), ["vKokeiluVihje"] = ("Teksti ilmestyy tähän.", "Your text appears here."), ["vJatkossa"] = ("Kuiskain käynnistyy jatkossa itsestään. Asetukset ja vanhat sanelut löydät ilmaisinalueen mikrofonikuvakkeesta kellon vierestä. Jos kuvake ei näy, napsauta nuolta ^.", "Kuiskain starts by itself from now on. Find settings and past dictations under the microphone icon in the notification area next to the clock. If you cannot see it, click the ^ arrow."),
       

        ["avain1"] = ("1. Tee ilmainen tili ja avaa avainsivu.", "1. Create a free account and open the API keys page."), ["avain2"] = ("2. Paina Create API Key. Salli vain Speech to Text.", "2. Press Create API Key. Allow only Speech to Text."), ["avain3"] = ("3. Kopioi avain ja liitä se tähän.", "3. Copy the key and paste it here."),
        ["avainLupa"] = ("Tarkista, että avaimella on lupa Speech to Text.", "Check that the key has the Speech to Text permission."), ["keskeyta"] = ("Keskeytä", "Pause"), ["jatkaLatausta"] = ("Jatka latausta", "Continue download"), ["koko"] = ("0,6 Gt", "0.6 GB"),
        ["varalle"] = ("Varalle ilman nettiä", "Offline backup"), ["varalleSelite"] = ("Jos netti tai ElevenLabs ei vastaa, Kuiskain käyttää oman koneen mallia.", "If the internet or ElevenLabs does not answer, Kuiskain uses the model on this computer."),

        // sanelut
        ["hae"] = ("Hae saneluista", "Search dictations"), ["eiOsumia"] = ("Ei osumia.", "No matches."), ["korjaaSana"] = ("Korjaa sana", "Correct a word"), ["kopioi"] = ("Kopioi teksti", "Copy text"), ["kuuntele"] = ("Kuuntele", "Play"), ["uudelleen"] = ("Tunnista uudelleen", "Transcribe again"),
        ["eiTekstia"] = ("Ei tekstiä. Tunnista uudelleen nuolesta.", "No text. Use the arrow to transcribe again."), ["eiTekstiaEikaAanta"] = ("Ei tekstiä.", "No text."),
        ["mOma"] = ("oma kone", "this computer"), ["mPeruttu"] = ("peruttu", "cancelled"), ["mHiljainen"] = ("ei puhetta", "no speech"), ["mVirhe"] = ("ei onnistunut", "failed"),
        ["korjausOhje"] = ("Napsauta väärin mennyttä sanaa. Kuiskain kirjoittaa sen jatkossa oikein.", "Click the wrong word. Kuiskain will write it correctly from now on."), ["vaarin"] = ("Väärin", "Wrong"), ["oikein"] = ("Oikein", "Right"),

        // sanasto
        ["nimet"] = ("Nimet ja termit", "Names and terms"), ["nimetSelite"] = ("Lisää nimet ja sanat, joita käytät usein. Mukaan mahtuu {0}, nyt {1}.", "Add names and words you use often. Up to {0}, now {1}."), ["uusiSana"] = ("Uusi sana", "New word"),
        ["korvaukset"] = ("Korvaukset", "Replacements"), ["korvauksetSelite"] = ("Aina väärin menevä sana vaihtuu oikeaksi. Taivutus säilyy: Git Hubista → GitHubista.", "A word that always comes out wrong is replaced with the right one."),
       

        // asetukset
        ["oNappaimet"] = ("Näppäimet", "Keys"), ["pitonappain"] = ("Pidä pohjassa ja puhu", "Hold and speak"),
        ["pitoAlt"] = ("AltGr-merkit, kuten @ ja €, toimivat edelleen.", "AltGr characters such as @ and € still work."), ["pitoShift"] = ("Windows voi ehdottaa Filter Keys -toimintoa, kun oikea Shift on pohjassa 8 sekuntia. Valitse silloin No.", "Windows may offer Filter Keys when right Shift is held for 8 seconds. Choose No."), ["pitoNiellaan"] = ("Näppäimen tavallinen toiminto ei ole käytössä, kun Kuiskain on auki.", "The key's normal function is off while Kuiskain is running."),
        ["nopea"] = ("Nopea painallus jättää sanelun päälle", "A quick tap keeps dictation on"),
        ["pika"] = ("Päälle ja pois", "Start and stop"), ["pikaPaina"] = ("Paina yhdistelmää…", "Press keys…"), ["pikaVihje"] = ("Valitse F-näppäin, Ctrl tai Alt ja välilyönti tai kaksi näppäimistä Ctrl, Alt ja Win ja kirjain.", "Use an F key, Ctrl or Alt plus Space, or two of Ctrl, Alt and Win plus a letter."),
        ["oTeksti"] = ("Teksti", "Text"), ["kieli"] = ("Kieli, jota puhun", "Language I speak"), ["kieliAuto"] = ("Tunnista itse", "Detect automatically"),
        ["enter"] = ("Paina Enter tekstin jälkeen", "Press Enter after the text"), ["enterSelite"] = ("Viesti lähtee heti, kun lopetat puhumisen.", "Your message is sent as soon as you stop speaking."), ["valilyonti"] = ("Lisää välilyönti tekstin perään", "Add a space after the text"),
        ["tayte"] = ("Poista täytesanat (öö, niinku) ja takeltelut", "Remove filler words and stutters"), ["numerot"] = ("Kirjoita luvut numeroina (viiskyt yheksän → 59)", "Write numbers as digits"),
        ["oTunnistus"] = ("Puheen tunnistus", "Speech recognition"),
        ["oAani"] = ("Ääni", "Sound"), ["mikrofoni"] = ("Mikrofoni", "Microphone"), ["mikkiOletus"] = ("Windowsin oletus", "Windows default"), ["merkkiaanet"] = ("Merkkiäänet", "Sound effects"),
        ["aanet"] = ("Säilytä äänitteet", "Keep recordings"), ["aanetSelite"] = ("Sanelut ja äänitteet tallentuvat vain tälle koneelle. Kun käytät ElevenLabs-avainta, ääni ja sanasto lähtevät ElevenLabsiin tunnistusta varten.", "Dictations and recordings are saved on this computer only. With an ElevenLabs key, your audio and vocabulary are sent to ElevenLabs for recognition."), ["aanet0"] = ("Vain epäonnistuneet", "Only failed ones"), ["aanetN"] = ("{0} päivää", "{0} days"),
        ["peruSanelu"] = ("Peru sanelu", "Cancel dictation"), ["valitse"] = ("Valitse", "Choose"), ["poistaPika"] = ("Poista pikanäppäin", "Remove shortcut"), ["oTiedot"] = ("Tietosi", "Your data"), ["lataaVersio"] = ("Lataa versio {0}", "Download version {0}"),
        ["asennusVirhe"] = ("Asennus ei onnistunut. Kuiskain toimii silti nyt. Yritä myöhemmin avaamalla ladattu tiedosto uudelleen.", "Installation failed. Kuiskain still works for now. Try again later by opening the downloaded file."), 
        ["valikkoSanelut"] = ("Sanelut ja sanojen korjaus…", "Dictations and corrections…"), ["valikkoSanasto"] = ("Sanasto…", "Vocabulary…"), ["valikkoAsetukset"] = ("Asetukset…", "Settings…"), ["valikkoOhje"] = ("Käyttöohje…", "User guide…"), ["ohjeTiedosto"] = ("KAYTTOOHJE.md", "GUIDE.md"),
        ["oSovellus"] = ("Sovellus", "App"), ["kayttoliittyma"] = ("Sovelluksen kieli", "App language"), ["kayttoliittymaAuto"] = ("Windowsin kieli", "Windows language"), ["pikkuikkuna"] = ("Näytä pieni ikkuna aina", "Always show the small window"), ["kirjautuessa"] = ("Käynnistä, kun kirjaudun Windowsiin", "Start when I sign in"), ["paivitykset"] = ("Kerro uudesta versiosta", "Tell me about new versions"),
        ["tyhjennaHistoria"] = ("Poista kaikki sanelut…", "Delete all dictations…"), ["tyhjennaVarmistus"] = ("Poistetaanko kaikki sanelut ja äänitteet? Tätä ei voi perua.", "Delete all dictations and recordings? This cannot be undone."),
        ["poistaSanelu"] = ("Poista Kuiskain tältä koneelta", "Uninstall Kuiskain"), ["poistaVarmistus"] = ("Poistetaanko Kuiskain?", "Uninstall Kuiskain?"), ["poistaTiedot"] = ("Poista myös sanelut, sanasto, avain ja asetukset", "Also delete dictations, vocabulary, key and settings"), ["versio"] = ("Versio {0}", "Version {0}"),

        // pieni ikkuna ja viestit
        ["peruVihje"] = ("Peru (Esc)", "Cancel (Esc)"), ["peruttu"] = ("Peruttu", "Cancelled"), ["leikepoydalla"] = ("Teksti on leikepöydällä: Ctrl+V", "Text is on the clipboard: Ctrl+V"), ["hiljaistaTallessa"] = ("Sanelu päättyi: teksti on saneluissa", "Dictation ended: text is in Dictations"), ["eiLiitetty"] = ("Liittäminen ei onnistunut: teksti on saneluissa", "Could not paste: text is in Dictations"),
        ["eiPuhetta"] = ("En kuullut puhetta", "I heard no speech"), ["eiMikrofonia"] = ("Mikrofoni ei ole käytössä", "Microphone not available"), ["mikkiEiVastaa"] = ("Mikrofoni ei vastaa", "The microphone does not respond"), ["levyVirhe"] = ("Levylle ei voi kirjoittaa", "Cannot write to disk"),
        ["aaniTallessa"] = (". Ääni on tallessa.", ". The recording is saved."), ["aaniPuuttuu"] = ("Ääntä ei enää ole", "The recording is gone"),
        ["varallaAvain"] = ("Avain puuttuu: oman koneen malli", "API key missing: used the model on this computer"), ["varallaAvainEiKelpaa"] = ("Avain ei kelpaa: oman koneen malli", "API key not accepted: used the model on this computer"), ["varallaKiintio"] = ("ElevenLabsin tunnit loppuivat: oman koneen malli", "ElevenLabs quota used up: used the model on this computer"), ["varallaVerkko"] = ("Ei yhteyttä: oman koneen malli", "No connection: used the model on this computer"),
        ["virheEiYhteytta"] = ("Ei yhteyttä", "No connection"), ["virheAikaLoppui"] = ("Palvelu ei vastannut ajoissa", "The service did not answer in time"), ["virheEiAvainta"] = ("Avain puuttuu", "API key missing"), ["virheAvainEiKelpaa"] = ("Avain ei kelpaa", "API key not accepted"),
        ["virheKiintioLoppui"] = ("ElevenLabsin tunnit loppuivat", "ElevenLabs quota used up"), ["virheEiMallia"] = ("Puhemalli puuttuu tältä koneelta", "No speech model on this computer"), ["virheEiPuhetta"] = ("En kuullut puhetta", "I heard no speech"), ["virheEiMikrofonia"] = ("Mikrofoni ei ole käytössä", "Microphone not available"), ["virheSuoritinEiRiita"] = ("Koneen suoritin on liian vanha omalle mallille", "This processor is too old for the local model"),

        // ilmaisinalue
        ["aloitaSanelu"] = ("Aloita sanelu", "Start dictation"), ["lopetaSanelu"] = ("Lopeta sanelu", "Stop dictation"), ["kopioiEdellinen"] = ("Kopioi edellinen: {0}", "Copy last: {0}"), ["viimeistele"] = ("Viimeistele käyttöönotto…", "Finish setup…"), ["uusiVersio"] = ("Uusi versio {0}, lataa…", "New version {0}, download…"), ["lopeta"] = ("Lopeta Kuiskain", "Quit Kuiskain"),
    };
}
