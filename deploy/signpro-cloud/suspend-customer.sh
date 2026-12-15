#!/usr/bin/env bash
# Usage: ./suspend-customer.sh <name> [resume]
# Suspend: stops the container (screens keep playing what they have; the console is offline). Resume starts it again.
set -euo pipefail; cd "$(dirname "$0")"
c="signpro-${1:?name}"
if [ "${2:-}" = resume ]; then docker start "$c" >/dev/null; echo "Resumed $c"; else docker stop "$c" >/dev/null; echo "Suspended $c"; fi
