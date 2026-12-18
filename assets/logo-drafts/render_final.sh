#!/bin/bash
# Render the final icon PNGs + final-sheet.png with headless Chrome. Usage: ./render_final.sh
set -e
cd "$(dirname "$0")"
CHROME="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
PAGE=$(mktemp -t swivelpage).html; F=final
shot() { # svg size out
  echo "<html><body style='margin:0;background:transparent'><img src='file://$PWD/$1' width='$2' height='$2' style='display:block'></body></html>" > "$PAGE"
  "$CHROME" --headless --disable-gpu --hide-scrollbars --force-device-scale-factor=1 \
    --default-background-color=00000000 --window-size=$2,$2 --screenshot="$3" "file://$PAGE" >/dev/null 2>&1
}
for s in 16 20 24 32 40 48; do shot $F/app-$s.svg $s $F/app-$s.png; done
for s in 64 128 256 512; do shot $F/master.svg $s $F/app-$s.png; done
for t in white black; do for s in 16 20 24 32; do shot $F/tray-$t-$s.svg $s $F/tray-$t-$s.png; done; done
"$CHROME" --headless --disable-gpu --hide-scrollbars --force-device-scale-factor=1 \
  --window-size=1180,1510 --screenshot="$PWD/final-sheet.png" "file://$PWD/final-sheet.html" >/dev/null 2>&1
rm -f "$PAGE"; echo done
