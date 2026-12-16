#!/usr/bin/env bash
# Usage: ./suspend-customer.sh <name> [resume]
# Suspend: stops the container (screens keep playing what they have; the console is offline). Resume starts it again.
# 16 Dec 2026: SUSPENDED=1 in the customer's file, so a suspended free account is not woken by a visit.
set -euo pipefail; cd "$(dirname "$0")"
n="${1:?name}"; c="signpro-$n"; f="customers/$n.env"
if [ "${2:-}" = resume ]; then sed -i '/^SUSPENDED=/d' "$f" 2>/dev/null || true; docker start "$c" >/dev/null; echo "Resumed $c"
else grep -q '^SUSPENDED=' "$f" 2>/dev/null || echo "SUSPENDED=1" >> "$f"; docker stop "$c" >/dev/null; echo "Suspended $c"; fi
