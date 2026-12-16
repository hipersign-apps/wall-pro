#!/usr/bin/env bash
# Usage: ./write-site.sh <name>  — writes the customer's HTTPS site for Caddy and reloads Caddy.
# 16 Dec 2026 (R1): a free customer's site sends visits to the host agent's wake socket while its container sleeps.
set -euo pipefail; cd "$(dirname "$0")"; set -a; . ./host.env; set +a
name="${1:?name}"; c="signpro-$name"; host="$name.${CUSTOMER_DOMAIN:-signpro.$DOMAIN}"
plan="$(grep -s '^PLAN=' "customers/$name.env" | cut -d= -f2 || true)"
if [ "$plan" = free ]; then
cat > "sites/$name.caddy" <<SITE
$host {
	encode gzip
	reverse_proxy $c:8080
	header Strict-Transport-Security "max-age=31536000"
	handle_errors 502 503 504 {
		reverse_proxy unix//run/hipersign-wake/wake.sock {
			header_up X-HS-Wake $name
		}
	}
}
SITE
else
cat > "sites/$name.caddy" <<SITE
$host {
	encode gzip
	reverse_proxy $c:8080
	header Strict-Transport-Security "max-age=31536000"
}
SITE
fi
docker exec signpro-caddy caddy reload --config /etc/caddy/Caddyfile >/dev/null
