#!/usr/bin/env bash
# Lists the customers on this host: name, company, state, memory used, data size.
cd "$(dirname "$0")"; set -a; . ./host.env; set +a
printf "%-22s %-28s %-10s %-10s %s\n" NAME COMPANY STATE MEMORY CREATED
for c in $(docker ps -a --filter label=hipersign.customer --format '{{.Names}}'); do
  n=$(docker inspect -f '{{index .Config.Labels "hipersign.customer"}}' "$c"); co=$(docker inspect -f '{{index .Config.Labels "hipersign.company"}}' "$c")
  st=$(docker inspect -f '{{.State.Status}}' "$c"); cr=$(docker inspect -f '{{index .Config.Labels "hipersign.created"}}' "$c")
  mem=$(docker stats --no-stream --format '{{.MemUsage}}' "$c" 2>/dev/null | cut -d/ -f1)
  printf "%-22s %-28s %-10s %-10s %s\n" "$n" "${co:0:28}" "$st" "${mem:--}" "$cr"
done
