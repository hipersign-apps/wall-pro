#!/usr/bin/env bash
# 16 Dec 2026: puts the newest Sign Pro player apps (Android APK + Windows setup) in the host's apps folder, from the
# repository's "player-apps" branch (one commit, replaced with each release: HipersignSignPlayer.apk,
# HipersignSignPlayer-Setup.exe, VERSION). Every customer's console then offers them under "Update players".
set -euo pipefail; cd "$(dirname "$0")"; set -a; . ./host.env; set +a
apps="${APPS_DIR:-/srv/signpro-apps}"; repo="$(git rev-parse --show-toplevel)"; tmp="$(mktemp -d)"
git -C "$repo" fetch -q --depth 1 origin player-apps
git -C "$repo" archive FETCH_HEAD | tar -x -C "$tmp"
for f in HipersignSignPlayer.apk HipersignSignPlayer-Setup.exe VERSION; do [ -s "$tmp/$f" ] || { echo "missing $f on the player-apps branch"; exit 1; }; done
mkdir -p "$apps/android" "$apps/connect"
# Replace in place (same folder, new files): the customers' read-only mounts see them at once.
cp "$tmp/HipersignSignPlayer.apk" "$apps/android/.new.apk" && mv -f "$apps/android/.new.apk" "$apps/android/HipersignSignPlayer.apk"
cp "$tmp/HipersignSignPlayer-Setup.exe" "$apps/connect/.new.exe" && mv -f "$apps/connect/.new.exe" "$apps/connect/HipersignSignPlayer-Setup.exe"
# 18 Dec 2026 (R2): the Linux / Raspberry Pi player, when the branch has it.
if [ -s "$tmp/HipersignSignPlayer-linux.deb" ]; then cp "$tmp/HipersignSignPlayer-linux.deb" "$apps/connect/.new.deb" && mv -f "$apps/connect/.new.deb" "$apps/connect/HipersignSignPlayer-linux.deb"; fi
# 18 Dec 2026 (R4): the BrightSign card files.
if [ -s "$tmp/HipersignSignPlayer-brightsign.zip" ]; then cp "$tmp/HipersignSignPlayer-brightsign.zip" "$apps/connect/.new.zip" && mv -f "$apps/connect/.new.zip" "$apps/connect/HipersignSignPlayer-brightsign.zip"; fi
cp "$tmp/VERSION" "$apps/android/VERSION"; cp "$tmp/VERSION" "$apps/connect/VERSION"
# 23 Dec 2026: COMMIT is the code this release was built from (upgrade.sh builds the cloud from it).
if [ -s "$tmp/COMMIT" ]; then cp "$tmp/COMMIT" "$apps/COMMIT"; else rm -f "$apps/COMMIT"; fi
rm -rf "$tmp"; echo "player apps $(cat "$apps/android/VERSION") in $apps"
