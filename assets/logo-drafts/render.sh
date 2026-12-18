#!/bin/bash
# Render SVG drafts to PNG with headless Chrome. Usage: ./render.sh
set -e
cd "$(dirname "$0")"
CHROME="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
TMP=$(mktemp -d)
mkdir -p png
shot() { # svg size out [bg]
  local bg=${4:-transparent}
  echo "<html><body style='margin:0;background:$bg'><img src='file://$PWD/$1' width='$2' height='$2' style='display:block'></body></html>" > "$TMP/p.html"
  "$CHROME" --headless --disable-gpu --hide-scrollbars --force-device-scale-factor=1 \
    --default-background-color=00000000 --window-size=$2,$2 --screenshot="$3" "file://$TMP/p.html" >/dev/null 2>&1
}
for v in a-pair b-turn c-loop; do
  for s in 256 48 32 16; do shot "$v.svg" $s "png/$v-$s.png"; done
  for t in white black; do
    for s in 32 16; do shot "$v-tray-$t.svg" $s "png/$v-tray-$t-$s.png"; done
  done
done
for v in b2-turn b3-turn; do
  for s in 256 48 32 16; do shot "$v.svg" $s "png/$v-$s.png"; done
  for s in 32 16; do shot "$v-small.svg" $s "png/$v-small-$s.png"; shot "$v-16plate.svg" $s "png/$v-16plate-$s.png"; done
  for t in white black; do
    for s in 32 16; do shot "$v-tray-$t.svg" $s "png/$v-tray-$t-$s.png"; done
  done
done
"$CHROME" --headless --disable-gpu --hide-scrollbars --force-device-scale-factor=1 \
  --window-size=900,1060 --screenshot="$PWD/preview-sheet-b.png" "file://$PWD/preview-b.html" >/dev/null 2>&1
# preview sheet
"$CHROME" --headless --disable-gpu --hide-scrollbars --force-device-scale-factor=1 \
  --window-size=720,1060 --screenshot="$PWD/preview-sheet.png" "file://$PWD/preview.html" >/dev/null 2>&1
rm -rf "$TMP"
echo done
