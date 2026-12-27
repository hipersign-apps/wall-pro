#!/usr/bin/env bash
# 27 Dec 2026: takes every picture of the Meet Pro user guide again (console/guide/meet/), from an invented demo site
# (the "Boardroom" of "Northgate Logistics Park") with the Simulator as the room screens' engine, and checks each numbered call-out still finds
# its button.   tools/guide/meet/capture.sh            pictures into console/guide/meet/ (then make-pdf.py --product meet)
#               tools/guide/meet/capture.sh --check    only the check
# In each console language (GUIDE_LANGS, default "en ar zh"). GUIDE_ONLY="room calendar": only those pictures again.
# Needs: the server built (server/bin/Release/net8.0), Google Chrome, Python with playwright and pillow.
# Never point it at a customer's site: it makes its own server on port 8096 with a fresh data folder.
set -euo pipefail; cd "$(dirname "$0")/../../.."
export GUIDE_WORK="${GUIDE_WORK:-/tmp/guide-meet-work}" GUIDE_PRODUCT=meet
rm -rf "$GUIDE_WORK/data"; [ -n "${GUIDE_ONLY:-}" ] || rm -rf "$GUIDE_WORK"; mkdir -p "$GUIDE_WORK/data"
srv="${GUIDE_SERVER:-server/bin/Release/net8.0}"
(cd "$srv" && TZ=Asia/Dubai WALLPRO_DATA="$GUIDE_WORK/data" nohup dotnet WallPro.Server.dll --ConsolePath="$PWD/../../../../console" --HttpPort=8096 --HttpsPort=8443 > "$GUIDE_WORK/server.log" 2>&1 &)
for i in $(seq 1 60); do curl -sf -o /dev/null http://127.0.0.1:8096/guide/ && break; sleep 1; done
python3 tools/guide/meet/seed.py
rc=0; for lang in ${GUIDE_LANGS:-en ar zh}; do GUIDE_LANG=$lang python3 tools/guide/meet/capture_all.py ${GUIDE_ONLY:-} || rc=$?; done
pkill -f "HttpPort=8096 --HttpsPort=8443" || true
[ $rc = 0 ] || exit $rc
for lang in ${GUIDE_LANGS:-en ar zh}; do GUIDE_LANG=$lang python3 tools/guide/update-pictures.py "$@" || rc=$?; done
exit $rc
