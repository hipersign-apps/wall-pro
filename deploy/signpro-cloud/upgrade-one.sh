#!/usr/bin/env bash
# 30 Dec 2026: ./upgrade-one.sh <customer>  — moves ONE customer to the newest finished build (a first try, e.g. adipoly).
# Nothing else changes: the other customers, the portal, Caddy, the shared player apps and the image for new customers
# (IMAGE in host.env) stay as they are. If the customer does not answer within 90 s it goes back to its old image.
#   ./upgrade-one.sh <customer> back   puts it back on the image it had before.
set -euo pipefail; cd "$(dirname "$0")"; set -a; . ./host.env; set +a
n="${1:?customer name, e.g. adipoly}"; f="customers/$n.env"; [ -f "$f" ] || { echo "No customer $n"; exit 1; }
old="$(sed -n 's/^CUST_IMAGE=//p' "$f")"; prev="customers/.$n.previous-image"
if [ "${2:-}" = back ]; then
  [ -s "$prev" ] || { echo "No earlier image is noted for $n"; exit 1; }; img="$(cat "$prev")"
else
  repo="$(git rev-parse --show-toplevel)"; git -C "$repo" fetch -q --depth 1 origin player-apps
  ver="$(git -C "$repo" show FETCH_HEAD:VERSION | tr -d '[:space:]')"; commit="$(git -C "$repo" show FETCH_HEAD:COMMIT | tr -d '[:space:]')"; short="${commit:0:7}"
  # MUST_HAVE=<commit>: stops when the newest finished build does not have that change yet.
  git -C "$repo" cat-file -e "$commit^{commit}" 2>/dev/null || git -C "$repo" fetch -q origin "$commit"
  if [ -n "${MUST_HAVE:-}" ] && ! git -C "$repo" merge-base --is-ancestor "$MUST_HAVE" "$commit"; then echo "The newest finished build ($ver, $short) does not have $MUST_HAVE yet: try again later. Nothing was changed."; exit 1; fi
  img="hipersign/signpro-cloud:$ver-$short"; [ "$old" = "$img" ] && { echo "$n is already on $img"; exit 0; }
  if ! docker image inspect "$img" >/dev/null 2>&1; then
    src="$(mktemp -d)"; trap 'rm -rf "$src"' EXIT; git -C "$repo" archive "$commit" | tar -x -C "$src"
    echo "building $img (a few minutes)…"; docker build -q --build-arg VERSION="$ver" -f "$src/deploy/signpro-cloud/Dockerfile" -t "$img" "$src" >/dev/null
  fi
fi
[ -n "$old" ] || old="$IMAGE"
./run-customer.sh "$n" "$img"; ok=0
for t in $(seq 1 18); do sleep 5; docker exec "signpro-$n" bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080' 2>/dev/null && { ok=1; break; }; done
if [ $ok = 1 ]; then echo "$old" > "$prev"; echo "DONE: only $n moved, $old -> $img"; else echo "FAILED: $n goes back to $old"; ./run-customer.sh "$n" "$old"; exit 1; fi
