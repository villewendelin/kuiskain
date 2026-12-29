# Kuiskaimen määrittely (Mac ja Windows)

Sama toiminta, samat asetukset ja samat tekstit molemmissa. Käyttöliittymä suomeksi, kun käyttöjärjestelmän kieli on suomi, muuten englanniksi. Kielen voi vaihtaa asetuksista.

## Kulku
1. Näppäin pohjassa: äänitys. Irrotus: teksti liitetään kursorin kohtaan.
2. Nopea painallus (alle 0,3 s): äänitys jää päälle kädet vapaana. Uusi painallus lopettaa. Voi ottaa pois käytöstä.
3. Erillinen pikanäppäin: päälle ja pois. Käyttäjä tallentaa sen painamalla haluamansa yhdistelmän, tai poistaa sen.
4. Esc äänityksen aikana: peru. Yli sekunnin sanelu jää historiaan.
5. Jos näppäin on osa toista pikanäppäintä (esim. Ctrl+C), sanelu hylätään hiljaa.
6. Hiljaista yli 60 s tai kesto yli 30 min, myös näppäin pohjassa: lopetetaan, teksti vain historiaan.
7. Liittäminen leikepöydän kautta siihen ohjelmaan, joka oli edessä sanelun loppuessa. Jos ohjelma on vaihtunut, teksti jää leikepöydälle. Leikepöydän entinen sisältö palautetaan 1,5 s kuluttua, ellei käyttäjä ole kopioinut muuta. Oma sisältö merkitään niin, ettei leikepöytähistoria tallenna sitä.
8. Peräkkäiset sanelut liitetään puhumisjärjestyksessä.
9. Ääni on levyllä koko sanelun ajan. Jos sovellus kaatuu, sanelu palautetaan käynnistyksessä.

10. Jos pitonäppäin on osa pikanäppäintä, yksi painallus tekee yhden asian: aloittaa tai lopettaa, ei molempia.
11. Pikanäppäimeksi kelpaa F-näppäin, Alt tai Ctrl ja välilyönti tai kaksi muokkausnäppäintä ja kirjain. Tavallisia yhdistelmiä (Ctrl+V, AltGr+2) ei hyväksytä.
12. Kun käyttäjä valitsee pikanäppäintä ja siirtyy toiseen ikkunaan, valinta peruuntuu ja näppäimet palaavat käyttöön.

## Tunnistus
- Ääntä aletaan lähettää pilveen vasta, kun sanelu on kestänyt sekunnin. Siihen asti se odottaa koneella.
- Tapa "pilvi": käyttäjän oma ElevenLabs-avain, malli scribe_v3_live, WebSocket (mac/lahde/Pilvi.swift). Sanasto menee keyterms-kenttään (enintään 100 sanaa ja 1000 merkkiä). Jos pilvi ei vastaa, käytetään oman koneen mallia, jos se on ladattu.
- Tapa "oma kone": Whisper, ilman avainta ja nettiä. Malli ladataan sovelluksessa edistymispalkin kanssa ja SHA-256 tarkistetaan. Muistia vähintään 16 Gt: Macissa ggml-large-v3-q5_0.bin. Muuten ja Windowsissa ggml-large-v3-turbo-q5_0.bin.
- Kieli: oletus käyttöjärjestelmän kieli. Vaihtoehto "tunnista itse" jättää language_code-kentän pois.

## Asetukset (JSON-kentät, oletus)
| Kenttä | Oletus | Mitä |
|---|---|---|
| kayttoliittyma | "auto" | auto, fi, en |
| kieli | alue Suomi: fi (paitsi jos koneen kieli on ruotsi), muuten järjestelmän kieli | puheen kieli, "auto" = tunnista itse |
| tapa | "pilvi" | pilvi tai paikallinen |
| pitonappain | Mac oikea ⌘, Windows oikea Ctrl | pohjassa pidettävä näppäin tai "ei" |
| nopeaPainallus | true | nopea painallus jättää päälle |
| pikanappain | Mac ⌥Välilyönti, Windows Ctrl+Alt+Välilyönti | päälle ja pois, voi olla tyhjä |
| lahetaEnterilla | false | paina Enter tekstin jälkeen (viesti lähtee heti) |
| valilyontiPeraan | true | välilyönti tekstin perään (ei, jos lahetaEnterilla) |
| mikrofoni | null | null = järjestelmän oletus |
| aanimerkit | true | merkkiäänet |
| siistiTaytesanat | true | öö, niinku ja takeltelut pois, vain kun kieli on suomi |
| numerotNumeroina | true | viiskyt yheksän → 59, vain kun kieli on suomi |
| pikkuikkunaAina | true | pieni ikkuna näkyy aina |
| aanetPaivia | 30 | montako päivää äänet säilyvät: 0 (vain epäonnistuneet), 7, 30, 90 |
| paivitykset | true | kerro uudesta versiosta (GitHub Releases, kerran päivässä) |

## Turvallisuus
- Avain ei koskaan lokiin, historiaan eikä näkyviin. Mac: tiedosto, jonka vain käyttäjä voi lukea. Windows: DPAPI.
- Lokiin ei kirjoiteta saneltua tekstiä.
- Mitään ei lähetetä muualle kuin ElevenLabsiin (vain tapa "pilvi"), Hugging Faceen (mallin lataus) ja GitHubiin (versiotarkistus).

## Käyttöönotto
Ensimmäinen ikkuna, kolme vaihetta: 1) luvat (Mac: mikrofoni ja tekstin liittäminen; Windows: mikrofonin kokeilu), 2) tunnistus: "Oma ElevenLabs-avain" (nopein ja tarkin, linkki avaimen tekoon, avain testataan heti) tai "Ilman avainta omalla koneella" (mallin lataus), 3) kokeilu: tekstikenttä, johon sanellaan heti, ja näppäimen vaihto samassa kohdassa.
