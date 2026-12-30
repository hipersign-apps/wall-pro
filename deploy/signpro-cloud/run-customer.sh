#!/usr/bin/env bash
# Usage: ./run-customer.sh <name> [image]  — (re)creates a customer's container from customers/<name>.env.
# Used by new-customer.sh and update-all.sh; the data volume is never touched.
set -euo pipefail; cd "$(dirname "$0")"; set -a; . ./host.env; set +a
n="${1:?name}"; c="signpro-$n"; f="customers/$n.env"; [ -f "$f" ] || { echo "No $f"; exit 1; }
[ -n "$(grep -s "^CLOUD_TOKEN=" "$f")" ] || echo "CLOUD_TOKEN=$(head -c 32 /dev/urandom | base64 | tr -dc A-Za-z0-9 | head -c 40)" >> "$f"; chmod 600 "$f"
set -a; . "$f"; set +a; img="${2:-${CUST_IMAGE:-$IMAGE}}"
# 16 Dec 2026: the player apps (Android and Windows) come from one folder on the host for every customer, so
# "Update players" in each console hands out the apps Hipersign last put there (./update-player-apps.sh).
apps="${APPS_DIR:-/srv/signpro-apps}"; mounts=()
[ -f "$apps/android/HipersignSignPlayer.apk" ] && mounts+=(-v "$apps/android:/app/android:ro")
[ -f "$apps/connect/HipersignSignPlayer-Setup.exe" ] && mounts+=(-v "$apps/connect:/app/connect:ro")
docker rm -f "$c" >/dev/null 2>&1 || true
docker run -d --name "$c" --hostname "$c" --restart unless-stopped --network signpro \
  --memory "${CUST_MEMORY:-$MEMORY}" --cpus "${CUST_CPUS:-$CPUS}" --pids-limit 512 \
  --label hipersign.customer="$n" --label hipersign.company="$COMPANY" --label hipersign.region="$REGION" --label hipersign.created="$CREATED" \
  -e TZ="$CUST_TZ" -e CLOUD_TOKEN="${CLOUD_TOKEN:-}" -e SMTP_HOST="${SMTP_HOST:-}" -e SMTP_PORT="${SMTP_PORT:-}" -e SMTP_USER="${SMTP_USER:-}" -e SMTP_PASS="${SMTP_PASS:-}" -e SMTP_FROM="${SMTP_FROM:-}" -e SMTP_TLS="${SMTP_TLS:-}" -e SIGNPRO_PLAN="${PLAN:-}" -v "$c-data:/data" "${mounts[@]}" "$img" >/dev/null
sed -i "s|^CUST_IMAGE=.*|CUST_IMAGE=$img|" "$f"
