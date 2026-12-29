#!/bin/zsh
# Oma allekirjoitus omassa avainnipussa, jotta Macin luvat (mikrofoni, Accessibility) säilyvät, kun sovelluksesta tehdään uusi versio.
set -e; J="$(cd "$(dirname "$0")/.." && pwd)"; N="$J/salaiset/kuiskain.keychain-db"; S="$J/salaiset/kuiskain.salasana"
if [ ! -f "$N" ]; then
  umask 077; mkdir -p "$(dirname "$N")"; T=$(mktemp -d); U="$J/salaiset/kesken.keychain-db"; trap 'rm -rf "$T"' EXIT INT TERM; rm -f "$U"
  openssl rand -hex 24 > "$S"
  printf '[req]\ndistinguished_name=d\nx509_extensions=v\nprompt=no\n[d]\nCN=Kuiskain\n[v]\nkeyUsage=critical,digitalSignature\nextendedKeyUsage=critical,codeSigning\nbasicConstraints=critical,CA:false\n' > $T/c.cnf
  /usr/bin/openssl req -x509 -newkey rsa:2048 -nodes -days 7300 -config $T/c.cnf -keyout $T/a.pem -out $T/s.pem 2>/dev/null
  /usr/bin/openssl pkcs12 -export -inkey $T/a.pem -in $T/s.pem -out $T/p.p12 -passout file:"$S"
  security create-keychain -p "$(cat "$S")" "$U"; security set-keychain-settings "$U"; security unlock-keychain -p "$(cat "$S")" "$U"
  security import $T/p.p12 -k "$U" -P "$(cat "$S")" -T /usr/bin/codesign >/dev/null
  security set-key-partition-list -S apple-tool:,apple: -s -k "$(cat "$S")" "$U" >/dev/null
  mv "$U" "$N"; rm -rf "$T"
fi
security unlock-keychain -p "$(cat "$S")" "$N"
H=$(security find-certificate -c "Kuiskain" -Z "$N" | awk '/SHA-1/{print $NF}')
VANHAT=("${(@f)$(security list-keychains -d user | sed 's/^ *"//;s/"$//' | grep -v '/kuiskain.keychain-db$')}")
[[ -n "$VANHAT[1]" && -n "$H" ]] || { echo "avainnippulistaa tai varmennetta ei saatu, keskeytetään"; exit 1; }
trap 'security list-keychains -d user -s "$VANHAT[@]"' EXIT INT TERM      # Macin oma lista palautuu aina, myös virheessä
security list-keychains -d user -s "$VANHAT[@]" "$N"
codesign --force --sign "$H" --keychain "$N" --identifier fi.villewendelin.kuiskain "$1"
codesign --verify --strict "$1"
