#!/bin/zsh
# Rakentaa Kuiskain.app:n kansioon rakennettu/. Tarvitsee vain Applen komentorivityökalut (xcode-select --install).
set -e; cd "$(dirname "$0")/.."; A=rakennettu/Kuiskain.app; U=rakennettu/uusi.app
rm -rf $U; mkdir -p $U/Contents/MacOS $U/Contents/Resources
[ -f resurssit/Kuiskain.icns ] || { T=$(mktemp -d)/Kuiskain.iconset; mkdir -p $T; swiftc -o rakennettu/kuvake tyokalut/kuvake.swift && rakennettu/kuvake $T && iconutil -c icns -o resurssit/Kuiskain.icns $T; }
nice -n 10 swiftc -O -swift-version 5 -target arm64-apple-macos15.0 -module-name Kuiskain -import-objc-header lahde/silta.h -I moottori lahde/*.swift -o $U/Contents/MacOS/Kuiskain \
  -L moottori -lwhisper -lggml -lggml-cpu -lggml-blas -lggml-metal -lggml-base -lc++ -framework Accelerate -framework Metal -framework MetalKit -framework Foundation -framework AppKit -framework SwiftUI -framework AVFoundation -framework Carbon -framework Network -framework ServiceManagement
cp resurssit/Info.plist $U/Contents/; cp resurssit/Kuiskain.icns moottori/LICENSE $U/Contents/Resources/
tyokalut/allekirjoita.sh $U
rm -rf $A; mv $U $A; echo "valmis: $A"
