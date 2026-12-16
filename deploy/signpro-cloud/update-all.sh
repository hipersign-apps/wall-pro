#!/usr/bin/env bash
# Usage: ./update-all.sh <new image> [how many]
# Moves customers to a new image one at a time (give "how many" for a first wave, e.g. 5, then run again for all).
# Each one must answer within 90 s; otherwise it goes back to its old image and the run stops.
set -euo pipefail; cd "$(dirname "$0")"; set -a; . ./host.env; set +a
new="${1:?image, e.g. hipersign/signpro-cloud:0.9.215}"; max="${2:-100000}"; i=0
for f in customers/*.env; do
  [ -e "$f" ] || continue; [ "$i" -ge "$max" ] && break
  n=$(basename "$f" .env); old=$(grep '^CUST_IMAGE=' "$f" | cut -d= -f2-); [ "$old" = "$new" ] && continue; i=$((i+1))
  was=$(docker inspect -f '{{.State.Status}}' "signpro-$n" 2>/dev/null || echo missing)
  ./run-customer.sh "$n" "$new"; ok=0
  for t in $(seq 1 18); do sleep 5; docker exec "signpro-$n" bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080' 2>/dev/null && { ok=1; break; }; done
  # 16 Dec 2026: a suspended customer, or a free one that was asleep, is stopped again after its update.
  if [ $ok = 1 ] && { grep -q '^SUSPENDED=' "$f" || [ "$was" = exited ]; }; then docker stop -t 20 "signpro-$n" >/dev/null; echo "updated $n (stopped again: it was $was)"; continue; fi
  if [ $ok = 1 ]; then echo "updated $n"; else echo "FAILED $n: back to $old"; ./run-customer.sh "$n" "$old"; exit 1; fi
done
echo "done ($i moved)"
