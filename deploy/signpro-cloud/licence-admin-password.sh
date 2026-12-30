#!/usr/bin/env bash
# 30 Dec 2026: sets a new password for the licence admin page (https://licence.hipersign.com/admin) and restarts only the
# licence container (a few seconds; customers' screens and the portal are not touched). The API key is kept.
#   bash licence-admin-password.sh
set -euo pipefail
KIT=/opt/hipersign/wall-pro/deploy/signpro-cloud; [ -f ./enable-licence.sh ] && KIT="$(pwd)"; cd "$KIT"
[ -f licence/.env ] || { echo "No licence/.env: run licence-online-setup.sh first."; exit 1; }
read -rsp "New password for the licence admin page (12+ characters): " p </dev/tty; echo
read -rsp "Type it again: " q </dev/tty; echo
[ "$p" = "$q" ] || { echo "The two do not match. Nothing changed."; exit 1; }
[ ${#p} -ge 12 ] || { echo "At least 12 characters, please. Nothing changed."; exit 1; }
cp -a licence/.env "/root/licence.env.$(date +%Y%m%d-%H%M%S).bak"
sed -i '/^LICENCE_ADMIN_PASSWORD=/d' licence/.env; printf 'LICENCE_ADMIN_PASSWORD=%s\n' "$p" >> licence/.env; chmod 600 licence/.env; unset p q
docker compose --env-file host.env up -d --no-deps --force-recreate licence >/dev/null 2>&1
echo "Done. Sign in at https://${LICENCE_HOST:-licence.hipersign.com}/admin with the new password."
