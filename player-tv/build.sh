#!/usr/bin/env bash
# Makes the Samsung (Tizen) and LG (webOS) app folders ready to package, and the BrightSign card zip:  player-tv/build.sh 0.9.231 <out-dir>
#   out/tizen/  → package and sign with Samsung's Tizen Studio CLI and a Samsung partner certificate:
#                   tizen package -t wgt -s <cert-profile> -- out/tizen   → SignPlayer.wgt (+ sssp_config.xml, size filled in)
#   out/webos/  → package with LG's CLI:  ares-package out/webos   → com.hipersign.signplayer_<ver>_all.ipk
# The signing certificates are Hipersign's own (Samsung / LG partner registration) and are never put in the repository.
# 18 Dec 2026, Sign Pro R2.
set -euo pipefail
ver="${1:?version}"; out="${2:?out dir}"; here="$(cd "$(dirname "$0")" && pwd)"
# Samsung wants a.b.c with each part at most 255 in config.xml: build N becomes 0.(N div 256).(N mod 256).
n="${ver##*.}"; tver="0.$((n / 256)).$((n % 256))"
for p in tizen webos brightsign; do
  rm -rf "$out/$p"; mkdir -p "$out/$p"
  d="$out/$p"; [ "$p" = brightsign ] && d="$out/brightsign/hipersign" && mkdir -p "$d"
  cp "$here/shared/shell.js" "$d/"; sed -i "s/var VER = '0.9.0';/var VER = '$ver';/" "$d/shell.js"
  sed "s/__PLATFORM__/$p/" "$here/shared/index.html" > "$d/index.html"
  cp "$here/shared/icon.png" "$d/icon.png"
done
# Samsung's b2bapis and webapis come from the display itself; LG's SCAP library (cordova + cordova-cd) from the LG kit.
sed -i 's#<!--PLATFORM-SCRIPTS-->#<script src="$WEBAPIS/webapis/webapis.js"></script><script src="$B2BAPIS/b2bapis/b2bapis.js"></script>#' "$out/tizen/index.html"
sed -i 's#<!--PLATFORM-SCRIPTS-->#<script src="cordova/cordova.js"></script><script src="cordova-cd/power.js"></script><script src="cordova-cd/deviceInfo.js"></script><script src="cordova-cd/signage.js"></script><script src="cordova-cd/sound.js"></script>#' "$out/webos/index.html"
sed "s/__VERSION__/$tver/" "$here/tizen/config.xml" > "$out/tizen/config.xml"
sed "s/__VERSION__/$tver/" "$here/tizen/sssp_config.xml" > "$out/sssp_config.xml.in"
sed "s/__VERSION__/$ver/" "$here/webos/appinfo.json" > "$out/webos/appinfo.json"
# 18 Dec 2026 (R4): BrightSign: autorun.brs at the root of the card, the page in hipersign/. No signing needed.
cp "$here/brightsign/autorun.brs" "$here/brightsign/hipersign.txt.example" "$out/brightsign/"
(cd "$out/brightsign" && rm -f ../HipersignSignPlayer-brightsign.zip && zip -qr ../HipersignSignPlayer-brightsign.zip .)
echo "Ready: $out/tizen (Tizen $tver) and $out/webos ($ver). LG: copy cordova/ and cordova-cd/ from LG's SCAP kit into $out/webos before packaging."
