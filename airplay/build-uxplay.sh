#!/usr/bin/env bash
# Builds the AirPlay receiver helper (UxPlay, GPLv3) for Wall Pro in an MSYS2 UCRT64 shell and stages it,
# with the GStreamer pieces it needs, in dist/airplay. Run from the repository root (CI: build.yml).
#
#   dist/airplay/uxplay.exe                 the receiver (separate program; Wall Pro starts it, see server/AirPlay.cs)
#   dist/airplay/*.dll                      its MSYS2 runtime: GLib, GStreamer, OpenSSL, libplist, FFmpeg (AAC/ALAC audio)
#   dist/airplay/lib/gstreamer-1.0/*.dll    the GStreamer plugins it uses
#   dist/airplay/gst-plugin-scanner.exe
#   dist/airplay/source/                    GPLv3 corresponding source: UxPlay at the pinned commit + Wall Pro's patch
set -euo pipefail

UXPLAY_REPO=https://github.com/FDH2/UxPlay.git
UXPLAY_COMMIT=566f3460e3cbb16c2c33a7ac607d3d2d0dd09b14   # UxPlay 1.74 (internal mDNS: no Apple Bonjour needed)
ROOT=$(pwd)
OUT=$ROOT/dist/airplay
WORK=$ROOT/build/uxplay

rm -rf "$WORK" "$OUT"
git -c core.autocrlf=false clone -q "$UXPLAY_REPO" "$WORK/src"
git -C "$WORK/src" checkout -q "$UXPLAY_COMMIT"
git -C "$WORK/src" apply --whitespace=nowarn "$ROOT/airplay/uxplay-wallpro.patch"

cmake -S "$WORK/src" -B "$WORK/build" -G Ninja -DCMAKE_BUILD_TYPE=Release -DUSE_MDNS=1
ninja -C "$WORK/build"

mkdir -p "$OUT/lib/gstreamer-1.0" "$OUT/source"
cp "$WORK/build/uxplay.exe" "$OUT/"
cp /ucrt64/libexec/gstreamer-1.0/gst-plugin-scanner.exe "$OUT/"
# Handy for support: lists what the bundled GStreamer can do.
cp /ucrt64/bin/gst-inspect-1.0.exe "$OUT/"

# Plugins used by UxPlay's mirror pipeline (appsrc ! h264parse ! rtph264pay ! udpsink) and audio player
# (appsrc ! avdec_aac/avdec_alac ! audioconvert ! audioresample ! volume ! level ! autoaudiosink).
PLUGINS="coreelements app typefindfunctions playback audioconvert audioresample volume videoconvertscale
         rtp rtpmanager udp autodetect directsound level audioparsers videofilter
         videoparsersbad wasapi wasapi2 libav"
for p in $PLUGINS; do
  f=/ucrt64/lib/gstreamer-1.0/libgst$p.dll
  if [ -f "$f" ]; then cp "$f" "$OUT/lib/gstreamer-1.0/"; else echo "::warning::GStreamer plugin $p not found"; fi
done

# Every DLL these need, from the UCRT64 tree only (Windows' own DLLs stay out). Repeats until nothing new
# turns up, so the DLLs' own dependencies come along too.
ucrt_deps() { { ldd "$1" 2>/dev/null || true; } | awk '{print $3}' | { grep -i '^/ucrt64/' || true; }; }
changed=1
while [ "$changed" = 1 ]; do
  changed=0
  for f in "$OUT"/*.exe "$OUT"/*.dll "$OUT"/lib/gstreamer-1.0/*.dll; do
    [ -f "$f" ] || continue
    for d in $(ucrt_deps "$f"); do
      b=$(basename "$d")
      if [ ! -f "$OUT/$b" ]; then cp "$d" "$OUT/"; changed=1; fi
    done
  done
done
echo "Bundled $(ls "$OUT"/*.dll | wc -l) DLLs"
# Fails the step if the receiver cannot start (a missing DLL shows here, not on a customer's PC).
"$OUT/uxplay.exe" -h > /dev/null 2>&1 || { echo "uxplay.exe -h failed with exit code $?"; exit 1; }

# GPLv3: ship the exact source we built from, with our patch and build script.
git -C "$WORK/src" archive --format=zip --prefix=UxPlay/ -o "$OUT/source/UxPlay-$UXPLAY_COMMIT.zip" "$UXPLAY_COMMIT"
cp "$ROOT/airplay/uxplay-wallpro.patch" "$ROOT/airplay/build-uxplay.sh" "$OUT/source/"
cp "$WORK/src/LICENSE" "$OUT/source/UxPlay-LICENSE.txt"
cat > "$OUT/source/README.txt" <<EOF
The AirPlay receiver in this folder (uxplay.exe) is UxPlay, free software under the GNU General Public
License version 3 (UxPlay-LICENSE.txt). It is a separate program that Hipersign Wall Pro starts and talks to.

Built from $UXPLAY_REPO at commit $UXPLAY_COMMIT
(UxPlay-$UXPLAY_COMMIT.zip), with uxplay-wallpro.patch applied, using build-uxplay.sh in MSYS2 UCRT64.
The DLLs next to uxplay.exe come from MSYS2 packages (https://packages.msys2.org); their sources are
available there. Hipersign will also provide this source on request for three years.
EOF

du -sh "$OUT"
ls "$OUT/lib/gstreamer-1.0"
