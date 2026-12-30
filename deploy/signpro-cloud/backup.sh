#!/usr/bin/env bash
# Nightly (cron: 30 21 * * * = 03:00 IST): every customer's data volume to BACKUP_DIR/<date>/<name>.tgz, kept 30 days.
# BACKUP_DIR should be another disk, or sync it to storage in another region afterwards, e.g.
#   rclone sync /srv/signpro-backups remote:signpro-backups-<region>
set -euo pipefail; cd "$(dirname "$0")"; set -a; . ./host.env; set +a
d="$BACKUP_DIR/$(date -u +%F)"; mkdir -p "$d"
for c in $(docker ps -a --filter label=hipersign.customer --format '{{.Names}}'); do
  docker run --rm -v "$c-data:/data:ro" -v "$d:/out" alpine tar czf "/out/${c#signpro-}.tgz" --exclude=./medialight -C /data . && echo "backed up $c"
done
# The licence server's database (orders, activations, trials). Copied while it runs, at 03:00 IST when almost nothing
# writes to it; the monthly restore test opens the copy to make sure it is whole.
[ -d licence/data ] && tar czf "$d/licence-data.tgz" -C licence data && echo "backed up licence data"
find "$BACKUP_DIR" -mindepth 1 -maxdepth 1 -type d -mtime +30 -exec rm -rf {} +
