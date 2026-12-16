#!/usr/bin/env bash
# Usage: ./set-plan.sh <name> free|paid  — moves a customer between the free plan and a paid one.
# The container is made again with the plan (its data volume is kept) and its site is rewritten. A paid plan still
# needs its licence activated (portal: Activate); until then the console shows the trial or the free plan's end.
set -euo pipefail; cd "$(dirname "$0")"
name="${1:?name}"; plan="${2:?free or paid}"; [ "$plan" = free ] || plan=paid
f="customers/$name.env"; [ -f "$f" ] || { echo "No such customer"; exit 1; }
if grep -q '^PLAN=' "$f"; then sed -i "s/^PLAN=.*/PLAN=$plan/" "$f"; else echo "PLAN=$plan" >> "$f"; fi
./run-customer.sh "$name"
./write-site.sh "$name"
echo "PLAN-SET $name $plan"
