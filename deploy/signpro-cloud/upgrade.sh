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
apps="${APPS_DIR:-/srv/signpro-apps}"; repo="$(git rev-parse --show-toplevel)"
build="$(cat "$apps/android/VERSION")"; ver="0.9.${build##*.}"
# 23 Dec 2026: the cloud gets the newest FINISHED build: its version (VERSION) and the code it was made from (COMMIT),
# both published by the build when all its tests pass. So the number shown always matches the code installed, and a
# push that is still building (or failed its tests) is never installed half-way. Older releases had no COMMIT: then
# the newest code is used, as before.
ctx="../.."; src=""
if [ -s "$apps/COMMIT" ]; then
  commit="$(tr -d '[:space:]' < "$apps/COMMIT")"
  git -C "$repo" cat-file -e "$commit^{commit}" 2>/dev/null || git -C "$repo" fetch -q origin "$commit"
  src="$(mktemp -d)"; git -C "$repo" archive "$commit" | tar -x -C "$src"; ctx="$src"
  short="${commit:0:7}"; echo "release $ver, built from code $short"
else
  short="$(git -C "$repo" rev-parse --short HEAD)"; echo "release $ver (no COMMIT in the release: newest code $short)"
fi
# A tag of version + commit, so customers move whenever the code changes.
img="hipersign/signpro-cloud:$ver-$short"
cur="$(sed -n 's/^IMAGE=//p' host.env)"
if [ "$cur" = "$img" ] && [ "${FORCE:-0}" != 1 ]; then
  echo "Every customer is already on $ver (code $short): there is no newer finished build yet."
else
  echo "building $img (a few minutes)…"
  docker build -q --build-arg VERSION="$ver" -f "$ctx/deploy/signpro-cloud/Dockerfile" -t "$img" "$ctx" >/dev/null
  sed -i "s|^IMAGE=.*|IMAGE=$img|" host.env
  ./update-all.sh "$img"
fi
# 24 Dec 2026: the user guide on the portal's address (https://<CUSTOMER_DOMAIN>/guide/), from the same code.
mkdir -p "${GUIDE_DIR:-/srv/signpro-guide}"; ./publish-guide.sh "$ctx" || echo "guide: not published"
[ -n "$src" ] && rm -rf "$src"
docker compose --env-file host.env up -d caddy >/dev/null 2>&1 && echo "caddy checked" || echo "caddy: check docker compose"
[ -f portal/.env ] && docker compose --env-file host.env --profile portal up -d --build portal >/dev/null && echo "portal rebuilt"
./customers.sh
echo "UPGRADE-DONE $ver"
