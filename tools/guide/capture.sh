#!/usr/bin/env bash
# 24 Dec 2026: takes every picture of the Sign Pro user guide again, from a demo site with invented content
# ("Lumen Coffee"), and checks each numbered call-out still finds its button.
#   tools/guide/capture.sh           pictures into console/guide/ (then run tools/guide/make-pdf.py)
#   tools/guide/capture.sh --check   only the check (the build runs this)
# In each console language (GUIDE_LANGS, default "en ar zh"): the pictures show the console in that language.
# Needs: the server built (server/bin/Release/net8.0), Google Chrome, Python with playwright, pillow, cairocffi.
# Never point it at a customer's site: it makes its own server on port 8096 with a fresh data folder.
set -euo pipefail; cd "$(dirname "$0")/../.."
export GUIDE_WORK="${GUIDE_WORK:-/tmp/guide-work}"
# GUIDE_ONLY="media users": take only those pictures again (the others are kept from the last run).
if [ -n "${GUIDE_ONLY:-}" ]; then rm -rf "$GUIDE_WORK/data" "$GUIDE_WORK/pics" /tmp/man-codes; else rm -rf "$GUIDE_WORK" /tmp/man-codes; fi; mkdir -p "$GUIDE_WORK/data"
srv="${GUIDE_SERVER:-server/bin/Release/net8.0}"
(cd "$srv" && WALLPRO_ROLE=signage-cloud TZ=Asia/Dubai WALLPRO_DATA="$GUIDE_WORK/data" nohup dotnet WallPro.Server.dll --ConsolePath="$PWD/../../../../console" --HttpPort=8096 --HttpsPort=0 > "$GUIDE_WORK/server.log" 2>&1 &)
for i in $(seq 1 60); do curl -sf http://127.0.0.1:8096/signage >/dev/null && break; sleep 1; done
python3 tools/guide/make_pics.py >/dev/null
ffmpeg -loglevel error -y -loop 1 -i "$GUIDE_WORK/pics/coffee-beans.png" -vf "zoompan=z='1+0.0015*on':d=150:s=1280x720,format=yuv420p" -t 6 -r 25 -c:v libx264 -preset veryfast "$GUIDE_WORK/pics/coffee-pour.mp4" 2>/dev/null || true
(nohup setsid python3 tools/guide/players.py 4 > "$GUIDE_WORK/players.log" 2>&1 &)
for i in $(seq 1 60); do [ "$(ls /tmp/man-codes 2>/dev/null | wc -l)" -ge 4 ] && break; sleep 1; done
python3 tools/guide/seed.py
sleep 45   # the screens play for a while, so the cards, live pictures and reports have something to show
rc=0; for lang in ${GUIDE_LANGS:-en ar zh}; do GUIDE_LANG=$lang python3 tools/guide/capture_all.py ${GUIDE_ONLY:-} || rc=$?; done
pkill -f tools/guide/players.py || true; pkill -f "HttpPort=8096 --HttpsPort=0" || true
[ $rc = 0 ] || exit $rc
for lang in ${GUIDE_LANGS:-en ar zh}; do GUIDE_LANG=$lang python3 tools/guide/update-pictures.py "$@" || rc=$?; done
exit $rc
