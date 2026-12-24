#!/usr/bin/env bash
# One-time: start the Hipersign portal at https://<CUSTOMER_DOMAIN> (e.g. https://signpro.hipersign.com).
#   ./enable-portal.sh
# Installs the host agent (systemd hs-agent.service, the portal's only way to manage customers), makes its token,
# writes portal/.env with a one-time setup code, adds the portal's Caddy site and starts the portal container.
# Prints the setup code: open the address and create the first owner account with it.
# Optional, in portal/.env afterwards: LICENCE_ADMIN_API_KEY (the same 32+ character key set on the licence server)
# so new customers get their licence order and activation automatically.
set -euo pipefail; cd "$(dirname "$0")"; set -a; . ./host.env; set +a
dom="${CUSTOMER_DOMAIN:?set CUSTOMER_DOMAIN in host.env}"
rnd() { head -c 48 /dev/urandom | base64 | tr -dc A-Za-z0-9 | head -c "$1"; }
install -d -m 755 /etc/hipersign /run/hipersign
[ -s /etc/hipersign/agent.token ] || { rnd 48 > /etc/hipersign/agent.token; }
chown root:1654 /etc/hipersign/agent.token; chmod 640 /etc/hipersign/agent.token
sed "s|/opt/hipersign/wall-pro/deploy/signpro-cloud|$(pwd)|" agent/hs-agent.service > /etc/systemd/system/hs-agent.service
systemctl daemon-reload; systemctl enable --now hs-agent >/dev/null; systemctl restart hs-agent; sleep 1
systemctl is-active --quiet hs-agent || { echo "hs-agent did not start: journalctl -u hs-agent"; exit 1; }
install -d -m 700 portal; install -d portal/data; chown 1654:1654 portal/data
if [ ! -f portal/.env ]; then
  code="$(rnd 6)-$(rnd 6)-$(rnd 6)"
  ( umask 077; printf 'PORTAL_SETUP_CODE=%s\nCUSTOMER_DOMAIN=%s\nLICENCE_URL=https://%s\nLICENCE_ADMIN_API_KEY=\n' "$code" "$dom" "${LICENCE_HOST:-licence.hipersignerp.cloud}" > portal/.env )
fi
cat > sites/_portal.caddy <<SITE
$dom {
	encode gzip
	reverse_proxy hipersign-portal:8080
	header Strict-Transport-Security "max-age=31536000"
}
SITE
mkdir -p "${GUIDE_DIR:-/srv/signpro-guide}"
docker compose --env-file host.env --profile portal up -d --build portal caddy
./publish-guide.sh || true   # 24 Dec 2026: the user guide at https://$dom/guide/
docker exec signpro-caddy caddy reload --config /etc/caddy/Caddyfile >/dev/null
echo "Portal: https://$dom"
grep '^PORTAL_SETUP_CODE=' portal/.env | sed 's/^PORTAL_SETUP_CODE=/Setup code (for the first owner account): /'
echo "PORTAL-DONE"
