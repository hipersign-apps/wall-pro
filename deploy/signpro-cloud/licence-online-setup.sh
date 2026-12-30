#!/usr/bin/env bash
# 30 Dec 2026: starts the licence server on this cloud host at https://licence.hipersign.com and connects the portal to it,
# so Sign Pro Cloud customers get their licence order (and activation) from the portal. Safe to run again.
#   bash licence-online-setup.sh [/root/hipersign-online-private.pem]
# Customers are not restarted: only the licence container starts, Caddy reloads, and the portal (staff only) restarts.
# No secret is in this file: the online signing key is copied in by Hipersign, the admin password is typed or made here,
# and the portal's API key is made here. Backups of every file changed go to /root/hs-backup-<time>/.
set -euo pipefail
KIT=/opt/hipersign/wall-pro/deploy/signpro-cloud; [ -f ./enable-licence.sh ] && KIT="$(pwd)"; cd "$KIT"
HOST="${LICENCE_HOST_NEW:-licence.hipersign.com}"
SRC="${1:-/root/hipersign-online-private.pem}"
PUB="MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAElRXJ58O4RkQR1L63HVUTLTrP19FFoVMdJvfiYxvX2Mp3kcKfyXOhkCdmgh+MP/NzW6gZVCS1UhBtIpddxBGgSQ=="
rnd() { head -c 64 /dev/urandom | base64 | tr -dc A-Za-z0-9 | head -c "$1"; }
setv() { if grep -q "^$2=" "$1"; then sed -i "s|^$2=.*|$2=$3|" "$1"; else printf '%s=%s\n' "$2" "$3" >> "$1"; fi; }
[ "$(id -u)" = 0 ] || { echo "Run as root."; exit 1; }
bk="/root/hs-backup-$(date +%Y%m%d-%H%M%S)"; install -d -m 700 "$bk"
cp -a host.env "$bk/"; [ -f portal/.env ] && cp -a portal/.env "$bk/portal.env"; [ -f portal/data/clients.json ] && cp -a portal/data/clients.json "$bk/"
[ -f licence/.env ] && cp -a licence/.env "$bk/licence.env"
echo "1/6 Backups in $bk"

# The online signing key: checked against the public key built into Sign Pro before it is used.
install -d -m 700 licence/keys; install -d -m 700 licence/data
if [ -f "$SRC" ]; then
  got="$(openssl pkey -in "$SRC" -pubout -outform DER 2>/dev/null | base64 -w0 || true)"
  [ "$got" = "$PUB" ] || { echo "That key is not Hipersign's online signing key ($SRC). Nothing changed."; exit 1; }
  install -m 600 "$SRC" licence/keys/hipersign-online-private.pem; shred -u "$SRC" 2>/dev/null || rm -f "$SRC"
fi
[ -f licence/keys/hipersign-online-private.pem ] || { echo "Copy hipersign-online-private.pem to $SRC first."; exit 1; }
echo "2/6 Signing key in place (matches Sign Pro's public key)"

# licence/.env: the admin password (for the /admin page) and the API key the portal uses.
touch licence/.env; chmod 600 licence/.env
if ! grep -q '^LICENCE_ADMIN_PASSWORD=.\{12,\}' licence/.env || grep -q 'set-me' licence/.env; then
  pw=""; if [ -r /dev/tty ]; then read -rsp "Type a password for the licence admin page (12+ characters), or press Enter to make one: " pw </dev/tty || true; echo; fi
  if [ ${#pw} -lt 12 ]; then pw="$(rnd 20)"; echo "Licence admin password (write it down now, it is not shown again): $pw"; fi
  sed -i '/^LICENCE_ADMIN_PASSWORD=/d' licence/.env; printf 'LICENCE_ADMIN_PASSWORD=%s\n' "$pw" >> licence/.env; unset pw
fi
grep -q '^LICENCE_ADMIN_API_KEY=.\{32,\}' licence/.env || { sed -i '/^LICENCE_ADMIN_API_KEY=/d' licence/.env; printf 'LICENCE_ADMIN_API_KEY=%s\n' "$(rnd 48)" >> licence/.env; }
KEY="$(grep '^LICENCE_ADMIN_API_KEY=' licence/.env | cut -d= -f2-)"
echo "3/6 licence/.env ready"

# The licence server and its HTTPS site (Caddy reloads; customers keep running).
setv host.env LICENCE_HOST "$HOST"
./enable-licence.sh
ok=""; for i in $(seq 1 40); do
  if curl -fsS --max-time 5 --resolve "$HOST:443:127.0.0.1" "https://$HOST/v1/ping" >/dev/null 2>&1; then ok=1; break; fi; sleep 3; done
[ -n "$ok" ] || { echo "https://$HOST does not answer yet (certificate?): docker logs signpro-caddy | tail; docker logs hipersign-licence | tail"; exit 1; }
echo "4/6 https://$HOST answers"

# The portal: same API key, new address. Orders for paid customers who have none yet, saved while the portal is stopped.
setv portal/.env LICENCE_URL "https://$HOST"; setv portal/.env LICENCE_ADMIN_API_KEY "$KEY"; chmod 600 portal/.env
docker compose --env-file host.env --profile portal stop portal >/dev/null
HOST="$HOST" KEY="$KEY" python3 - <<'PY'
import json, os, subprocess
host, key, f = os.environ["HOST"], os.environ["KEY"], "portal/data/clients.json"
cl = json.load(open(f)) if os.path.exists(f) else {}
for name, p in cl.items():
    tier = (p.get("tier") or "").lower()
    if tier in ("", "free") or p.get("orderId"): continue
    comp = subprocess.run(["docker", "inspect", "--format", '{{index .Config.Labels "hipersign.company"}}', "signpro-" + name], capture_output=True, text=True).stdout.strip() or name
    body = {"customer": comp, "seats": 1, "products": [{"p": "signage", "tier": tier, "qty": int(p.get("screens") or 1), "until": p.get("until")}],
            "note": f"Sign Pro Cloud: {name} (made by licence-online-setup.sh, 30 Dec 2026)"}
    r = subprocess.run(["curl", "-fsS", "--max-time", "20", "--resolve", f"{host}:443:127.0.0.1", "-X", "POST", f"https://{host}/admin/api/orders",
                        "-H", "Content-Type: application/json", "-H", "X-Admin-Key: " + key, "-d", json.dumps(body)], capture_output=True, text=True)
    if r.returncode != 0: print(f"  {name}: order NOT made ({r.stderr.strip()})"); continue
    o = json.loads(r.stdout)["order"]; p["orderId"], p["code"] = o["id"], o["code"]
    print(f"  {name}: order {o['id']} ({tier}, {body['products'][0]['qty']} screens, until {p.get('until') or 'no end'}) code {o['code']}")
tmp = f + ".tmp"; json.dump(cl, open(tmp, "w"), indent=2); os.chown(tmp, 1654, 1654); os.replace(tmp, f)
PY
docker compose --env-file host.env --profile portal up -d --no-deps --force-recreate portal >/dev/null
echo "5/6 Portal connected to https://$HOST"
echo "6/6 Done. Next: in each customer's console set System > Licence > licence server to https://$HOST, then press Activate in the portal."
echo "LICENCE-SETUP-DONE"
