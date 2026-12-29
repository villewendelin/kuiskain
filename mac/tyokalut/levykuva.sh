#!/bin/zsh
# Tekee jaettavan levykuvan julkaisu/Kuiskain-Mac.dmg.
set -e; cd "$(dirname "$0")/.."; tyokalut/rakenna.sh
if find rakennettu/Kuiskain.app -name '*.key' -o -name 'asetukset.json' -o -name 'sanasto.json' | grep -q .; then echo "PYSÄYTETTY: paketissa on omia tietoja"; exit 1; fi
[ -x rakennettu/venv/bin/dmgbuild ] || { python3 -m venv rakennettu/venv; rakennettu/venv/bin/pip install -q --disable-pip-version-check dmgbuild==1.6.5; }
D=../julkaisu/Kuiskain-Mac.dmg; mkdir -p ../julkaisu; rm -f $D
[ ! -e /Volumes/Kuiskain ] || { echo "PYSÄYTETTY: Kuiskain-levykuva on auki, poista se Finderissa"; exit 1; }
R=$(mktemp -d); rakennettu/venv/bin/dmgbuild -s tyokalut/levykuva.py Kuiskain $R/raaka.dmg >/dev/null
hdiutil attach -quiet -nobrowse $R/raaka.dmg; swiftc -o $R/viite tyokalut/taustaviite.swift; $R/viite /Volumes/Kuiskain/.background.tiff $R/tausta $R/raaka.dmg
rakennettu/venv/bin/python tyokalut/taustaviite.py /Volumes/Kuiskain/.DS_Store $R/tausta; sync; hdiutil detach -quiet /Volumes/Kuiskain || { sleep 2; hdiutil detach -quiet -force /Volumes/Kuiskain; }
hdiutil convert -quiet $R/raaka.dmg -format UDZO -o $D
# Levykuva avataan aina ennen julkaisua: komennon onnistuminen ei todista, että tiedosto toimii.
hdiutil verify -quiet $D; L=$(mktemp -d); hdiutil attach -quiet -nobrowse -readonly -mountpoint "$L" $D
codesign --verify --strict "$L/Kuiskain.app" && [ -L "$L/Applications" ] && echo "levykuva avautuu ja allekirjoitus on ehjä"; hdiutil detach -quiet "$L"
shasum -a 256 $D
