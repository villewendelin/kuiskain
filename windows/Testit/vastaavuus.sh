#!/bin/zsh
# Todistaa Macissa, että Windowsin siistijä (Ydin/Siistija.cs) antaa saman tuloksen kuin Macin (mac/lahde/Siistija.swift).
# Käyttö: Testit/vastaavuus.sh <Macin Kuiskaimen ohjelmatiedosto>
set -e; cd "$(dirname "$0")"; T=$(mktemp -d); trap 'rm -rf "$T"' EXIT; mkdir "$T/m" "$T/w"
cat > "$T/m/sanasto.json" <<'J'
{"sanat":[],"korvaukset":[
{"id":"5F83E0D5-8F73-4C79-AE57-753F316E10E1","vaarin":"Git Hub","oikein":"GitHub"},
{"id":"5F83E0D5-8F73-4C79-AE57-753F316E10E2","vaarin":"Erik","oikein":"Eric"},
{"id":"5F83E0D5-8F73-4C79-AE57-753F316E10E3","vaarin":"Jyväs kylä","oikein":"Jyväskylä"},
{"id":"5F83E0D5-8F73-4C79-AE57-753F316E10E4","vaarin":"A+B","oikein":"$1\\C"},
{"id":"5F83E0D5-8F73-4C79-AE57-753F316E10E5","vaarin":"sata pros","oikein":"100 %"}]}
J
cp "$T/m/sanasto.json" "$T/w/"; echo '{"kieli":"fi"}' > "$T/w/asetukset.json"; [ -z "$3" ] || echo '{"kieli":"fi"}' > "$T/m/asetukset.json"
R="${2:-vastaavuus.txt}"
KUISKAIN_KANSIO="$T/m" "$1" --siisti < "$R" > "$T/mac.txt"
KUISKAIN_KANSIO="$T/w" dotnet bin/Debug/net10.0/Testit.dll --siisti < "$R" > "$T/win.txt"
if diff "$T/mac.txt" "$T/win.txt"; then echo "SAMA TULOS: $(wc -l < "$T/win.txt" | tr -d ' ') riviä, joista siistijä muutti $(diff "$R" "$T/win.txt" | grep -c '^>')"; else echo "TULOKSET EROAVAT"; exit 1; fi
