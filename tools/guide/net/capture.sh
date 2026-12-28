#!/usr/bin/env bash
# 28 Dec 2026: takes every picture of the Net Pro user guide again (console/guide/net/), from Net Pro's own sample
# network (netpro -demo: "Sample Trading Co.", nothing real), and checks each numbered call-out still finds its button.
#   tools/guide/net/capture.sh            pictures into console/guide/net/ (then make-pdf.py --product net)
#   tools/guide/net/capture.sh --check    only the check
# In each language (GUIDE_LANGS, default "en ar zh"). GUIDE_ONLY="devices map": only those pictures again.
# Needs: the Net Pro source beside this repository (NETPRO_SRC, default ../net-pro), Go, Google Chrome, Python with
# playwright and pillow. It runs two Net Pros of its own on ports 9095 and 9096 with fresh data folders; never a customer's.
set -euo pipefail; cd "$(dirname "$0")/../../.."
export GUIDE_WORK="${GUIDE_WORK:-/tmp/guide-net-work}" GUIDE_PRODUCT=net
src="${NETPRO_SRC:-$PWD/../net-pro}"; export NETPRO_STRINGS="$src/web/strings.txt"; cp "$NETPRO_STRINGS" tools/guide/net/netpro-strings.txt   # the guide's labels in Arabic and Chinese (make-content.py)
rm -rf "$GUIDE_WORK/demo" "$GUIDE_WORK/fresh"; [ -n "${GUIDE_ONLY:-}" ] || rm -rf "$GUIDE_WORK"; mkdir -p "$GUIDE_WORK"
(cd "$src" && go build -o "$GUIDE_WORK/netpro" .)
nohup "$GUIDE_WORK/netpro" -demo -data "$GUIDE_WORK/demo" -port 9443 -http 9095 > "$GUIDE_WORK/demo.log" 2>&1 &
d=$!; nohup "$GUIDE_WORK/netpro" -data "$GUIDE_WORK/fresh" -port 9453 -http 9096 > "$GUIDE_WORK/fresh.log" 2>&1 &
f=$!; trap 'kill $d $f 2>/dev/null || true' EXIT
for i in $(seq 1 60); do curl -sf -o /dev/null http://127.0.0.1:9095/ && curl -sf -o /dev/null http://127.0.0.1:9096/ && break; sleep 1; done
sleep 5   # the sample network fills its charts
rc=0; for lang in ${GUIDE_LANGS:-en ar zh}; do GUIDE_LANG=$lang python3 tools/guide/net/capture_all.py ${GUIDE_ONLY:-} || rc=$?; done
[ $rc = 0 ] || exit $rc
for lang in ${GUIDE_LANGS:-en ar zh}; do GUIDE_LANG=$lang python3 tools/guide/update-pictures.py "$@" || rc=$?; done
exit $rc
