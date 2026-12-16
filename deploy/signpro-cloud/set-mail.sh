#!/usr/bin/env bash
# 16 Dec 2026: Hipersign's mailbox for customers' "Forgot password?" links and alerts.
#   ./set-mail.sh mail.hipersign.com noreply@hipersign.com
# Asks for the mailbox password (not shown, not in the shell history), saves SMTP_* in host.env (chmod 600), sends a
# test email to the mailbox itself, then restarts each customer so it picks the settings up.
# Port 587 with STARTTLS (.NET's mail client does not do port 465).
set -euo pipefail; cd "$(dirname "$0")"
host="${1:?mail server, e.g. mail.hipersign.com}"; user="${2:?mailbox, e.g. noreply@hipersign.com}"
read -r -s -p "Password of $user: " pass; echo
[ -n "$pass" ] || { echo "no password typed"; exit 1; }
chmod 600 host.env
for k in SMTP_HOST SMTP_PORT SMTP_USER SMTP_PASS SMTP_FROM SMTP_TLS; do sed -i "/^$k=/d" host.env; done
{ echo "SMTP_HOST=$host"; echo "SMTP_PORT=587"; echo "SMTP_USER=$user"; printf 'SMTP_PASS=%q\n' "$pass"; echo "SMTP_FROM=$user"; echo "SMTP_TLS=1"; } >> host.env
SMTP_PASS="$pass" python3 - "$host" "$user" <<'PY'
import os, smtplib, ssl, sys
from email.message import EmailMessage
host, user = sys.argv[1], sys.argv[2]
m = EmailMessage(); m["From"] = user; m["To"] = user; m["Subject"] = "Hipersign Sign Pro Cloud: mail test"
m.set_content("This mailbox now sends the Sign Pro Cloud password-reset links and alerts.")
with smtplib.SMTP(host, 587, timeout=30) as s:
    s.starttls(context=ssl.create_default_context()); s.login(user, os.environ["SMTP_PASS"]); s.send_message(m)
print("MAIL-TEST-OK: a test email was sent to", user)
PY
for f in customers/*.env; do n="$(basename "$f" .env)"; ./run-customer.sh "$n" >/dev/null && echo "restarted $n"; done
echo "MAIL-DONE"
