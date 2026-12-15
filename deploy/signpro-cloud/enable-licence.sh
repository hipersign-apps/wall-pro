#!/usr/bin/env bash
# Starts the licence server on this host once licence/.env (admin password), licence/keys/hipersign-online-private.pem and
# (when moving) licence/data/licences.db are in place, and adds its HTTPS site. Point licence.hipersignerp.cloud here after.
set -euo pipefail; cd "$(dirname "$0")"; set -a; . ./host.env; set +a
[ -f licence/keys/hipersign-online-private.pem ] || { echo "Put the ONLINE signing key in licence/keys/ first"; exit 1; }
grep -q 'set-me' licence/.env && { echo "Set LICENCE_ADMIN_PASSWORD in licence/.env first"; exit 1; }
chmod 600 licence/.env licence/keys/*.pem; chown -R 1654 licence/data licence/keys
sed "s|{\$LICENCE_HOST}|${LICENCE_HOST:-licence.hipersignerp.cloud}|" licence/licence.caddy.template > sites/licence.caddy
docker compose --env-file host.env up -d --build licence
docker exec signpro-caddy caddy reload --config /etc/caddy/Caddyfile >/dev/null
echo "Licence server running. Now point ${LICENCE_HOST:-licence.hipersignerp.cloud} at this server."
