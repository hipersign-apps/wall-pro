#!/usr/bin/env bash
# Builds hipersign-sign-player_<version>_all.deb (one package for x86 PCs and Raspberry Pi: it is scripts around the
# system's Chromium). Usage: player-linux/build-deb.sh 0.9.231 [out-dir]   (18 Dec 2026)
set -euo pipefail
ver="${1:?version}"; out="${2:-.}"; here="$(cd "$(dirname "$0")" && pwd)"
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
cp -a "$here/pkg/." "$tmp/"
echo "$ver" > "$tmp/opt/hipersign-sign-player/VERSION"
sed -i "s/^Version: .*/Version: $ver/" "$tmp/DEBIAN/control"
chmod 755 "$tmp/DEBIAN" "$tmp/DEBIAN/postinst" "$tmp/DEBIAN/prerm" "$tmp/opt/hipersign-sign-player/"hs-player*
find "$tmp" -type d -exec chmod 755 {} +
mkdir -p "$out"
dpkg-deb --root-owner-group -Zxz --build "$tmp" "$out/hipersign-sign-player_${ver}_all.deb" >/dev/null
cp "$out/hipersign-sign-player_${ver}_all.deb" "$out/HipersignSignPlayer-linux.deb"
echo "$out/hipersign-sign-player_${ver}_all.deb"
