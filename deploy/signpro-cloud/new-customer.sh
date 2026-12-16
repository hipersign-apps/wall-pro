#!/usr/bin/env bash
# Usage: ./new-customer.sh <name> "<Company>" [<IANA time zone>]
#   name: a-z, 0-9 and -, 3 to 30 characters; becomes https://<name>.<CUSTOMER_DOMAIN>
# Creates the customer's own volume and container (Sign Pro only) and its HTTPS site in Caddy.
set -euo pipefail
cd "$(dirname "$0")"; set -a; . ./host.env; set +a
name="${1:-}"; company="${2:-}"; tz="${3:-Asia/Kolkata}"
[[ "$name" =~ ^[a-z0-9][a-z0-9-]{1,28}[a-z0-9]$ ]] || { echo "Name: 3-30 of a-z, 0-9 and -"; exit 1; }
[ -n "$company" ] && [[ "$company" != *$'\n'* ]] && [[ "$company" != *'"'* ]] || { echo "Give the company name (no quotes)"; exit 1; }
[ -e "/usr/share/zoneinfo/$tz" ] || { echo "Unknown time zone: $tz"; exit 1; }
c="signpro-$name"; host="$name.${CUSTOMER_DOMAIN:-signpro.$DOMAIN}"
[ -f "customers/$name.env" ] && { echo "$name exists already"; exit 1; }
umask 077   # customers/*.env hold each customer's portal token
printf 'COMPANY="%s"\nCUST_TZ=%s\nCREATED=%s\nCUST_IMAGE=%s\nCLOUD_TOKEN=%s\n' "$company" "$tz" "$(date -u +%FT%TZ)" "$IMAGE" "$(head -c 32 /dev/urandom | base64 | tr -dc A-Za-z0-9 | head -c 40)" > "customers/$name.env"
docker volume create "$c-data" >/dev/null
./run-customer.sh "$name"
cat > "sites/$name.caddy" <<SITE
$host {
	encode gzip
	reverse_proxy $c:8080
	header Strict-Transport-Security "max-age=31536000"
}
SITE
docker exec signpro-caddy caddy reload --config /etc/caddy/Caddyfile >/dev/null
echo "Ready: https://$host"
echo "First sign-in: admin / admin (a new password is asked). Licence: a Sign Pro order on the licence server"
echo "(any PC), then the customer types the activation code under Licence & features."
