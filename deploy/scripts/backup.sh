#!/bin/sh
# Nightly pg_dump of the whole database (custom format, compressed), keeping BACKUP_KEEP_DAYS days.
#   backup.sh          take one backup now
#   backup.sh --loop   run forever, one backup a day at BACKUP_HOUR (container time zone)
# Restore: see docs/deployment.md.
set -eu
KEEP="${BACKUP_KEEP_DAYS:-14}"
HOUR="${BACKUP_HOUR:-2}"

backup_once() {
  stamp=$(date +%Y%m%d-%H%M%S)
  tmp="/backups/.coldstore-$stamp.dump.partial"
  out="/backups/coldstore-$stamp.dump"
  # Dumped as the superuser so row-level security does not hide any tenant's rows.
  pg_dump --format=custom --compress=9 --file="$tmp" "${PGDATABASE:-coldstore}"
  mv "$tmp" "$out"
  echo "$(date -Iseconds) backup written: $out ($(du -h "$out" | cut -f1))"
  find /backups -maxdepth 1 -name 'coldstore-*.dump' -mtime +"$KEEP" -print -delete
}

if [ "${1:-}" != "--loop" ]; then
  backup_once
  exit 0
fi

echo "Backups daily at $HOUR:00, keeping $KEEP days"
last=""
while true; do
  today=$(date +%Y-%m-%d)
  if [ "$(date +%H | sed 's/^0//')" = "$HOUR" ] && [ "$last" != "$today" ]; then
    if backup_once; then last="$today"; else echo "$(date -Iseconds) backup FAILED" >&2; fi
  fi
  sleep 300
done
