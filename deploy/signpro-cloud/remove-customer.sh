#!/usr/bin/env bash
# Usage: ./remove-customer.sh <name>
# Removes the container and its HTTPS site. The data volume is KEPT (30-day hold); delete it later with
#   docker volume rm signpro-<name>-data      (only after a final backup and the customer's written OK)
set -euo pipefail; cd "$(dirname "$0")"
n="${1:?name}"; c="signpro-$n"
if [ "${YES:-}" != 1 ]; then read -r -p "Remove $c (data volume kept)? Type the name to confirm: " ok; [ "$ok" = "$n" ] || { echo "Not removed"; exit 1; }; fi
docker rm -f "$c" >/dev/null || true; rm -f "sites/$n.caddy"; mv "customers/$n.env" "customers/$n.env.removed-$(date -u +%F)" 2>/dev/null || true
docker exec signpro-caddy caddy reload --config /etc/caddy/Caddyfile >/dev/null
echo "Removed $c; volume $c-data kept"
