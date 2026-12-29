<p align="center"><img src="kuvat/kuvake.png" width="110" alt=""></p>
<h1 align="center">Kuiskain</h1>
<p align="center"><b>Pidä näppäintä pohjassa, puhu ja päästä irti. Teksti ilmestyy kursorin kohtaan missä tahansa ohjelmassa.</b><br>
Ilmainen ja avoin. Mac ja Windows. · <a href="README.en.md">In English</a></p>

<p align="center">
<a href="https://github.com/villewendelin/kuiskain/releases/latest/download/Kuiskain-Mac.dmg"><b>⬇ Lataa Macille</b></a>
&nbsp;&nbsp;·&nbsp;&nbsp;
<a href="https://github.com/villewendelin/kuiskain/releases/latest/download/Kuiskain-Windows.exe"><b>⬇ Lataa Windowsille</b></a>
</p>

<p align="center"><img src="kuvat/aanittaa.png" width="260" alt="Pieni ikkuna näyttää, että Kuiskain kuuntelee"></p>

## Asennus Maciin

Tarvitset Macin, jossa on Applen siru (M1 tai uudempi) ja macOS 15 tai uudempi. Tarkista molemmat omenavalikosta: **Tietoja tästä Macista**.

1. Avaa ladattu **Kuiskain-Mac.dmg** ja raahaa Kuiskain kansioon **Applications**.
2. Avaa Kuiskain Applications-kansiosta. Mac estää sen ensimmäisellä kerralla, koska sovellus ei ole Applen tarkistama. Paina **Valmis** (Done), älä korostettua roskakoripainiketta.
3. Avaa **Järjestelmäasetukset → Tietosuoja ja suojaus** (System Settings → Privacy & Security). Vieritä alas ja paina Kuiskaimen kohdalla **Avaa kuitenkin** (Open Anyway). Paina samaa myös seuraavassa ikkunassa ja vahvista Macin salasanalla tai sormenjäljellä. Tämä tehdään vain kerran.
4. Kuiskain opastaa loput: kaksi lupaa, tunnistustapa ja kokeilu.

## Asennus Windowsiin

Tarvitset 64-bittisen Windows 10:n tai 11:n.

1. Avaa ladattu **Kuiskain-Windows.exe**. Jos Edge pysäyttää latauksen, avaa sen kohdalta **⋯** ja valitse **Säilytä** (Keep), **Näytä lisää** ja **Säilytä silti**.
2. Windows voi varoittaa tuntemattomasta julkaisijasta. Paina **Lisätietoja** (More info) ja sitten **Suorita joka tapauksessa** (Run anyway).
3. Kuiskain opastaa loput.

## Käyttö

Pidä **oikeaa ⌘** (Mac) tai **oikeaa Ctrl** (Windows) pohjassa, puhu ja päästä irti. Näppäimen voi vaihtaa asetuksista, ja viestin voi lähettää automaattisesti Enterillä.

**[Lue käyttöohje](KAYTTOOHJE.md)**: näppäimet, sanasto, asetukset ja apu, jos jokin ei toimi.

<p align="center"><img src="kuvat/asetukset.png" width="560" alt="Kuiskaimen asetukset"></p>

## Kaksi tapaa muuttaa puhe tekstiksi

| | Oma ElevenLabs-avain | Ilman avainta, omalla koneella |
|---|---|---|
| Nopeus | Teksti tulee lähes heti | Macissa muutama sekunti. Windowsissa hidas: lyhytkin lause voi kestää 5–20 sekuntia |
| Tarkkuus | Paras | Enemmän virheitä |
| Hinta | Ilmainen taso riittää kokeiluun, sen jälkeen [ElevenLabsin hinnat](https://elevenlabs.io/pricing/api) | Ilmainen |
| Minne ääni menee | ElevenLabsiin, samoin sanasto | Ei minnekään |

Saat avaimen [ElevenLabsin avainsivulta](https://elevenlabs.io/app/settings/api-keys). Salli avaimelle vain **Speech to Text**. Älä anna avaintasi muille.

## Yksityisyys

- Kuiskain kuuntelee vain, kun käynnistät sanelun. Jos näppäin on osa tavallista pikanäppäintä, esimerkiksi ⌘C, äänitys hylätään.
- Sanelut, äänitteet, sanasto ja avain tallentuvat vain omalle koneellesi.
- Jos käytät ElevenLabs-avainta, ääni ja sanasto lähtevät ElevenLabsiin jo puheen aikana. Siksi myös kesken peruttu yli sekunnin sanelu on voinut ehtiä sinne. Palvelu käsittelee ne [omien ehtojensa](https://elevenlabs.io/privacy-policy) mukaan.
- Ilman avainta ääni ei lähde koneeltasi.
- Sovellus ei kerää käyttötietoja. Se on yhteydessä vain ElevenLabsiin (jos käytät avainta), Hugging Faceen (kun lataat mallin) ja GitHubiin (kun se tarkistaa, onko uutta versiota).

## Rakenna itse

- **Mac:** `xcode-select --install`, sitten `mac/tyokalut/rakenna.sh`. Valmis sovellus on kansiossa `mac/rakennettu`.
- **Windows:** .NET 10 SDK, sitten `windows/rakenna.ps1`.

Toiminta on kuvattu tiedostossa [yhteiset/MAARITTELY.md](yhteiset/MAARITTELY.md).

## Lisenssi

[MIT](LICENSE). Oman koneen tunnistus käyttää [whisper.cpp](https://github.com/ggml-org/whisper.cpp)-kirjastoa (MIT) ja OpenAI:n Whisper-mallia (MIT). Kaikki kirjastot: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
