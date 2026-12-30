#!/usr/bin/env bash
# 24 Dec 2026: the Sign Pro user guide on the portal's own address (https://<CUSTOMER_DOMAIN>/guide/, e.g.
# https://signpro.hipersign.com/guide/), open without signing in, so sales can send the link to prospects.
#   ./publish-guide.sh [source folder]     (upgrade.sh runs it with the release's code; default: this checkout)
# Copies console/guide/ and the guide's fonts into ${GUIDE_DIR:-/srv/signpro-guide}, which Caddy serves read-only, and
# makes sure the portal's Caddy site serves /guide/ and /vendor/fonts/ from there (everything else stays the portal).
set -euo pipefail; cd "$(dirname "$0")"; set -a; . ./host.env; set +a
src="${1:-../..}"; dir="${GUIDE_DIR:-/srv/signpro-guide}"
[ -s "$src/console/guide/index.html" ] || { echo "no guide in $src/console/guide"; exit 0; }
tmp="$(mktemp -d "${dir%/}.new.XXXX")"
cp -r "$src/console/guide" "$tmp/guide"
mkdir -p "$tmp/guide/vendor/fonts"; cp "$src"/console/vendor/fonts/manrope-latin-*.woff2 "$src"/console/vendor/fonts/noto-sans-arabic-*.woff2 "$tmp/guide/vendor/fonts/" 2>/dev/null || true   # Arabic too, for the Arabic guide
# 30 Dec 2026: the guide videos (about 350 MB, too big for the repository) are kept on this server in $dir/videos,
# fetched once from the Hipersign website, and linked into the guide, so cloud customers play them from here.
vids="$dir/videos"; mkdir -p "$vids"
for f in $(grep -o "\['[a-z]*', {[^}]*}, '[A-Za-z-]*'\]" "$src/console/guide/videos.js" | sed -E "s/^\['([a-z]+)'.*'([A-Za-z-]+)'\]$/\2-\1/"); do
  for l in en ar zh; do n="$f-$l.mp4"
    [ -s "$vids/$n" ] || { curl -fsS --max-time 300 -o "$vids/$n.part" "https://hipersign.com/guides/videos/$n" && mv "$vids/$n.part" "$vids/$n" || { rm -f "$vids/$n.part"; echo "video $n: not fetched (the guide uses the website's copy)"; }; }
  done
done
mkdir -p "$tmp/guide/videos"; cp -al "$vids/." "$tmp/guide/videos/" 2>/dev/null || cp -r "$vids/." "$tmp/guide/videos/"
chmod -R a+rX "$tmp"
# Swap in one step, so a visitor never sees half a guide.
mkdir -p "$dir"; rm -rf "$dir.old"; [ -d "$dir/guide" ] && mv "$dir/guide" "$dir.old"; mv "$tmp/guide" "$dir/guide"; rm -rf "$tmp" "$dir.old"
# The portal's site: add the guide (only once enable-portal.sh has made the site).
site=sites/_portal.caddy
if [ -f "$site" ] && ! grep -q 'handle /guide/' "$site"; then
  dom="${CUSTOMER_DOMAIN:?set CUSTOMER_DOMAIN in host.env}"
  cat > "$site" <<SITE
$dom {
	encode gzip
	redir /guide /guide/ 308
	handle /guide/* {
		root * /srv/signpro-guide
		file_server
		header Cache-Control "no-cache"
	}
	handle /vendor/fonts/* {
		root * /srv/signpro-guide/guide
		file_server
	}
	handle {
		reverse_proxy hipersign-portal:8080
	}
	header Strict-Transport-Security "max-age=31536000"
}
SITE
  docker exec signpro-caddy caddy reload --config /etc/caddy/Caddyfile >/dev/null 2>&1 || true
fi
echo "guide published in $dir/guide"
