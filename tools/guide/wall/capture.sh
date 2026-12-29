#!/usr/bin/env bash
# 26 Dec 2026: takes every picture of the Wall Pro user guide again (console/guide/wall/), from an invented demo site
# ("Northgate Logistics Park") with the Simulator as the wall engine, and checks each numbered call-out still finds
# its button.   tools/guide/wall/capture.sh            pictures into console/guide/wall/ (then make-pdf.py --product wall)
#               tools/guide/wall/capture.sh --check    only the check
# In each console language (GUIDE_LANGS, default "en ar zh"). GUIDE_ONLY="wall grid": only those pictures again.
# Needs: the server built (server/bin/Release/net8.0), Google Chrome, Python with playwright and pillow.
# Never point it at a customer's site: it makes its own server on port 8096 with a fresh data folder.
set -euo pipefail; cd "$(dirname "$0")/../../.."
export GUIDE_WORK="${GUIDE_WORK:-/tmp/guide-wall-work}" GUIDE_PRODUCT=wall
rm -rf "$GUIDE_WORK/data"; [ -n "${GUIDE_ONLY:-}" ] || rm -rf "$GUIDE_WORK"; mkdir -p "$GUIDE_WORK/data"
srv="${GUIDE_SERVER:-server/bin/Release/net8.0}"
(cd "$srv" && TZ=Asia/Dubai WALLPRO_DATA="$GUIDE_WORK/data" nohup dotnet WallPro.Server.dll --ConsolePath="$PWD/../../../../console" --HttpPort=8096 --HttpsPort=0 > "$GUIDE_WORK/server.log" 2>&1 &)
# a second controller that reports to this one (the Sites page), and a pretend ONVIF PTZ camera
mkdir -p "$GUIDE_WORK/data2"; (cd "$srv" && WALLPRO_DATA="$GUIDE_WORK/data2" nohup dotnet WallPro.Server.dll --ConsolePath="$PWD/../../../../console" --HttpPort=8097 --HttpsPort=0 --RemotePort=8091 > "$GUIDE_WORK/server2.log" 2>&1 &)
(nohup python3 tools/onvif-mock.py --port 8099 > "$GUIDE_WORK/onvif.log" 2>&1 &)
for i in $(seq 1 60); do curl -sf -o /dev/null http://127.0.0.1:8096/guide/ && curl -sf -o /dev/null http://127.0.0.1:8097/guide/ && break; sleep 1; done
python3 tools/guide/wall/seed.py
rc=0; for lang in ${GUIDE_LANGS:-en ar zh}; do GUIDE_LANG=$lang python3 tools/guide/wall/capture_all.py ${GUIDE_ONLY:-} || rc=$?; done
pkill -f "HttpPort=8096 --HttpsPort=0" || true; pkill -f "HttpPort=8097 --HttpsPort=0" || true; pkill -f "onvif-mock.py --port 8099" || true
[ $rc = 0 ] || exit $rc
for lang in ${GUIDE_LANGS:-en ar zh}; do GUIDE_LANG=$lang python3 tools/guide/update-pictures.py "$@" || rc=$?; done
exit $rc
