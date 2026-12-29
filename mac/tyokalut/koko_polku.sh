#!/bin/zsh
# Koko käyttäjän polku puhtaalla testikoneella (GitHub Actions). ÄLÄ aja omalla koneella: muuttaa lupatietokantaa ja äänilaitteita.
[ "$GITHUB_ACTIONS" = true ] || { echo "vain testikoneella"; exit 2; }
cd "$(dirname "$0")/../.."; mkdir -p tulos; R=$PWD/tulos; V=0
kuva(){ screencapture -x $R/$1.png; }
ok(){ echo "ok    $1" | tee -a $R/tulos.txt; }; vika(){ echo "VIKA  $1" | tee -a $R/tulos.txt; V=1; }
# Painaa käyttöönoton sinistä painiketta oikealla hiiren klikkauksella ja varmistaa kuvasta, että näkymä vaihtui.
paina(){ osascript -e 'tell application "System Events" to set frontmost of process "Kuiskain" to true'; sleep 1; screencapture -x -R112,30,740,120 /tmp/ennen.png
  local w=($(osascript -e 'tell application "System Events" to tell (first window of process "Kuiskain" whose name is "Kuiskain") to return (get position) & (get size)' | tr -d ,)); echo "ikkuna $w"
  /tmp/hiiri $((w[1]+w[3]-60)) $((w[2]+w[4]-42)); sleep 2; screencapture -x -R112,30,740,120 /tmp/jalkeen.png
  cmp -s /tmp/ennen.png /tmp/jalkeen.png && vika "painike ei vaihtanut näkymää ($1)" || ok "painike ($1)"; }
muistio(){ osascript -e 'tell application "System Events" to get value of text area 1 of scroll area 1 of window 1 of process "TextEdit"' 2>&1; }
sw_vers | tee $R/kone.txt; sysctl -n machdep.cpu.brand_string hw.memsize hw.ncpu | tee -a $R/kone.txt; csrutil status | tee -a $R/kone.txt

# 1. Virtuaalinen äänikaapeli: koneen puhe menee suoraan mikrofoniin
brew install --quiet --cask blackhole-2ch >/dev/null 2>&1; brew install --quiet switchaudio-osx >/dev/null 2>&1; sudo killall coreaudiod; sleep 3
SwitchAudioSource -t input -s "BlackHole 2ch"; SwitchAudioSource -t output -s "BlackHole 2ch"

cat > $R/nappain.swift <<'S'
import CoreGraphics
import Foundation
// nappain <koodi> <lippu> <sekunteja>: pitää muokkausnäppäintä pohjassa kuten käyttäjä
let a = CommandLine.arguments, k = CGKeyCode(a[1])!, l = UInt64(a[2])!, s = Double(a[3])!
let src = CGEventSource(stateID: .hidSystemState)
func p(_ alas: Bool) { let e = CGEvent(keyboardEventSource: src, virtualKey: k, keyDown: alas)!; e.type = .flagsChanged; e.flags = CGEventFlags(rawValue: alas ? l : 0); e.post(tap: .cghidEventTap) }
p(true); usleep(UInt32(s * 1e6)); p(false); usleep(100_000)
S
cat > $R/hiiri.swift <<'S'
import CoreGraphics
import Foundation
let p = CGPoint(x: Double(CommandLine.arguments[1])!, y: Double(CommandLine.arguments[2])!)
for t in [CGEventType.mouseMoved, .leftMouseDown, .leftMouseUp] { CGEvent(mouseEventSource: nil, mouseType: t, mouseCursorPosition: p, mouseButton: .left)!.post(tap: .cghidEventTap); usleep(150_000) }
S
for o in nappain hiiri; do swiftc -O -o /tmp/$o $R/$o.swift && rm $R/$o.swift; done

# 2. Lataus selaimella: karanteenimerkintä kuten Safarissa, sitten raahaus Applications-kansioon
Q="0081;$(printf %x $(date +%s));Safari;$(uuidgen)"; xattr -w com.apple.quarantine "$Q" julkaisu/Kuiskain-Mac.dmg
sudo spctl --global-enable 2>/dev/null; spctl --status
open julkaisu/Kuiskain-Mac.dmg; sleep 5; kuva 01_levykuva
[ -d "/Volumes/Kuiskain/Kuiskain.app" ] && ok "levykuva avautuu" || vika "levykuva ei avaudu"
cp -R /Volumes/Kuiskain/Kuiskain.app /Applications/; xattr -w com.apple.quarantine "$Q" /Applications/Kuiskain.app
open /Applications/Kuiskain.app & sleep 8; kuva 02_ensimmainen_avaus      # open odottaa estoikkunan vastausta
osascript -e 'tell application "System Events" to get value of static texts of window 1 of process "CoreServicesUIAgent"' 2>&1 | head -c 600 | tee -a $R/tulos.txt; echo >> $R/tulos.txt
pgrep -x Kuiskain >/dev/null && echo "prosessi on olemassa, katso kuva 02" | tee -a $R/tulos.txt || ok "macOS estää ensimmäisen avauksen, kuten ohje sanoo"
osascript -e 'tell application "System Events" to tell process "CoreServicesUIAgent" to click button "Done" of window 1' >/dev/null 2>&1; sleep 1
osascript -e 'tell application "Finder" to close every window' >/dev/null 2>&1 &
open "x-apple.systempreferences:com.apple.settings.PrivacySecurity.extension?Security"; sleep 7; kuva 03_open_anyway
osascript -e 'tell application "System Events" to tell process "System Settings" to get name of buttons of groups of scroll area 1 of group 1 of group 3 of splitter group 1 of group 1 of window 1' 2>&1 | head -c 400; echo
/tmp/hiiri 788 521; sleep 4; kuva 03b_open_anyway_painettu      # tästä eteenpäin Mac kysyy vahvistuksen ja salasanan, jota testikoneella ei ole
osascript -e 'tell application "System Events" to get value of static texts of window 1 of process "CoreServicesUIAgent"' 2>&1 | head -c 400; echo
pkill -x "System Settings"; killall CoreServicesUIAgent 2>/dev/null; sleep 1
xattr -dr com.apple.quarantine /Applications/Kuiskain.app       # sama lopputulos kuin Open Anyway

# 3. Käyttöönotto
defaults write -g AppleLanguages '("en")'; hdiutil detach -quiet /Volumes/Kuiskain
open /Applications/Kuiskain.app; sleep 5; kuva 04_luvat; pgrep -x Kuiskain >/dev/null && ok "sovellus käynnistyi" || vika "sovellus ei käynnistynyt"
AV=$(date +%s); for T in kTCCServiceMicrophone; do sqlite3 "$HOME/Library/Application Support/com.apple.TCC/TCC.db" "INSERT OR REPLACE INTO access(service,client,client_type,auth_value,auth_reason,auth_version,indirect_object_identifier,flags,last_modified) VALUES('$T','fi.villewendelin.kuiskain',0,2,3,1,'UNUSED',0,$AV);"; done
sudo sqlite3 "/Library/Application Support/com.apple.TCC/TCC.db" "INSERT OR REPLACE INTO access(service,client,client_type,auth_value,auth_reason,auth_version,indirect_object_identifier,flags,last_modified) VALUES('kTCCServiceAccessibility','fi.villewendelin.kuiskain',0,2,3,1,'UNUSED',0,$AV);"
sudo killall tccd; sleep 1; pkill -x Kuiskain; sleep 2; open /Applications/Kuiskain.app; sleep 5; kuva 05_luvat_annettu
paina Continue; sleep 2; kuva 06_tunnistustapa
# Malli ladataan sovelluksen omalla latauksella oikeasta osoitteesta
/Applications/Kuiskain.app/Contents/MacOS/Kuiskain --lataa | tee $R/lataus.txt; grep -q valmis $R/lataus.txt && ok "puhemalli latautui" || vika "puhemallin lataus"
pkill -x Kuiskain; sleep 1; K="$HOME/Library/Application Support/Kuiskain"
python3 - "$K/asetukset.json" <<'P'
import json,os,sys
p=sys.argv[1]; d=json.load(open(p)) if os.path.exists(p) else {}
d.update(tapa="paikallinen",kieli="en"); json.dump(d,open(p,"w"))
P
open /Applications/Kuiskain.app; sleep 5; paina Continue; sleep 2; kuva 07_malli_valmis; paina Continue; sleep 2; kuva 08_kokeile

# 4. Näppäin pohjaan, puhe mikrofoniin, näppäin ylös
CMD="54 1048592"        # oikea Command: maskCommand | oikean puolen bitti
sanele(){ /tmp/nappain ${=CMD} $2 & sleep 0.6; say -v Samantha "$1"; wait %+ 2>/dev/null; }
sanele "Hello, this is my first dictation." 4; sleep 1; kuva 09_kokeile_kasittelee; sleep 20; kuva 10_kokeile_teksti
valmis(){ grep -q '"kayttoonotettu" : true' "$K/asetukset.json"; }
sleep 8; paina Done; kuva 11_valmis; valmis && ok "käyttöönotto tallentui" || vika "käyttöönotto ei tallentunut"
touch $R/muistio.txt; open -a TextEdit $R/muistio.txt; sleep 5; osascript -e 'tell application "System Events" to set frontmost of process "TextEdit" to true'; sleep 1
printf 'vanha leikepoyta' | pbcopy
sanele "The meeting starts at nine tomorrow morning." 4.5 & sleep 2.5; kuva 12_sanelu_kaynnissa; wait; sleep 15; kuva 13_textedit
T1=$(muistio); echo "TextEdit: $T1" | tee -a $R/tulos.txt
[[ "${T1:l}" == *meeting*tomorrow* ]] && ok "teksti tuli toiseen ohjelmaan" || vika "teksti ei tullut toiseen ohjelmaan"
[ "$(pbpaste)" = "vanha leikepoyta" ] && ok "leikepöytä palautui" || vika "leikepöytä: $(pbpaste | head -c 80)"
# Kädet vapaana: nopea painallus päälle, toinen pois
/tmp/nappain ${=CMD} 0.1; sleep 0.6; say -v Samantha "Hands free works too."; sleep 0.5; /tmp/nappain ${=CMD} 0.1; sleep 15; kuva 14_kadet_vapaana
T2=$(muistio); echo "TextEdit: $T2" | tee -a $R/tulos.txt; [[ "${T2:l}" == *free* ]] && ok "kädet vapaana -tila" || vika "kädet vapaana -tila"
open /Applications/Kuiskain.app; sleep 3; kuva 15_sanelut
cp "$K"/loki*(N) $R/; ls -la "$K" > $R/kansio.txt; for f in "$K"/sanelut.json "$K"/historia*(N); do [ -f "$f" ] && cp "$f" $R/; done
grep -q "^VIKA" $R/tulos.txt && V=1
exit $V
