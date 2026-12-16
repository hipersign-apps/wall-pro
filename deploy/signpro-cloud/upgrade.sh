#!/usr/bin/env bash
# 16 Dec 2026: one command to move the Sign Pro Cloud host to the newest release:
#   ./upgrade.sh
# git pull → player apps → image hipersign/signpro-cloud:<version> → every customer moved in turn (update-all.sh,
# with roll-back) → the portal rebuilt. The version is the player apps' build (the CI run number).
set -euo pipefail; cd "$(dirname "$0")"
git -C "$(git rev-parse --show-toplevel)" pull -q
./update-player-apps.sh
# 16 Dec 2026 (R1): the host agent (it lets free accounts sleep and wakes them) and Caddy's mounts follow the kit.
mkdir -p /run/hipersign-wake
systemctl restart hs-agent 2>/dev/null && echo "host agent restarted" || true
set -a; . ./host.env; set +a
build="$(cat "${APPS_DIR:-/srv/signpro-apps}/android/VERSION")"; ver="0.9.${build##*.}"
# A new tag for every upgrade (version + commit), so customers always move even when the player apps are unchanged.
img="hipersign/signpro-cloud:$ver-$(git -C "$(git rev-parse --show-toplevel)" rev-parse --short HEAD)"
echo "building $img (a few minutes)…"
docker build -q --build-arg VERSION="$ver" -f Dockerfile -t "$img" ../.. >/dev/null
sed -i "s|^IMAGE=.*|IMAGE=$img|" host.env
./update-all.sh "$img"
docker compose --env-file host.env up -d caddy >/dev/null 2>&1 && echo "caddy checked" || echo "caddy: check docker compose"
[ -f portal/.env ] && docker compose --env-file host.env --profile portal up -d --build portal >/dev/null && echo "portal rebuilt"
./customers.sh
echo "UPGRADE-DONE $ver"
