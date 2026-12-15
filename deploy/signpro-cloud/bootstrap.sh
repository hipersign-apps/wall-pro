#!/usr/bin/env bash
# One-time setup of a new Sign Pro Cloud host (Ubuntu 22.04/24.04, run as root from this folder after cloning the repo).
#   ./bootstrap.sh <acme-email>
# Firewall (22, 80, 443 only), 2 GB swap, host.env, the Docker image, Caddy, nightly backups and a "demo" customer.
# The licence server is NOT started here: see README "Licence server" (./enable-licence.sh when its key and data are in place).
set -euo pipefail; cd "$(dirname "$0")"
email="${1:?give the email for certificate notices}"
ufw allow OpenSSH >/dev/null; ufw allow 80/tcp >/dev/null; ufw allow 443/tcp >/dev/null; ufw --force enable >/dev/null; echo "firewall: 22, 80, 443"
if ! swapon --show | grep -q .; then fallocate -l 2G /swapfile && chmod 600 /swapfile && mkswap /swapfile >/dev/null && swapon /swapfile && echo '/swapfile none swap sw 0 0' >> /etc/fstab; echo "swap: 2 GB"; fi
timedatectl set-timezone Asia/Kolkata || true
if [ ! -f host.env ]; then
  cp host.env.example host.env
  sed -i "s|^ACME_EMAIL=.*|ACME_EMAIL=$email|; s|^IMAGE=.*|IMAGE=hipersign/signpro-cloud:local|; s|^REGION=.*|REGION=us-1|; s|^BACKUP_DIR=.*|BACKUP_DIR=/srv/signpro-backups|" host.env
fi
mkdir -p /srv/signpro-backups licence/data licence/keys
[ -f licence/.env ] || { umask 077; echo "LICENCE_ADMIN_PASSWORD=set-me-before-enabling" > licence/.env; }
echo "building the Sign Pro image (a few minutes)…"
docker build -q -f Dockerfile -t hipersign/signpro-cloud:local ../.. >/dev/null
docker compose --env-file host.env up -d caddy
{ crontab -l 2>/dev/null | grep -v signpro-cloud/backup.sh || true; echo "30 3 * * * $(pwd)/backup.sh >> /var/log/signpro-backup.log 2>&1"; } | crontab -
[ -f customers/demo.env ] || ./new-customer.sh demo "Hipersign demo" Asia/Kolkata
./customers.sh
echo "BOOTSTRAP-DONE"
