#!/bin/sh
# Noční pg_dump do Cloudflare R2.
# Každý den v BACKUP_HOUR (místní čas dle TZ) vytvoří komprimovaný dump (pg_dump -Fc),
# zašifruje ho veřejným klíčem age (BACKUP_AGE_RECIPIENT; soukromý klíč drží jen vlastník, na serveru není),
# nahraje ho do s3://$R2_BUCKET/db/ a smaže zálohy starší než BACKUP_KEEP_DAYS.
# Bez BACKUP_AGE_RECIPIENT se nezálohuje (nešifrovaný dump se do R2 nikdy nenahraje).
# Obnova: docs/ZALOHY.md
# RUN_ONCE=1 provede jednu zálohu hned a skončí (ruční test / obnova).
set -u

: "${BACKUP_HOUR:=3}"
: "${BACKUP_KEEP_DAYS:=30}"

log() { echo "[$(date '+%Y-%m-%d %H:%M:%S')] $*"; }

do_backup() {
  if [ -z "${R2_ACCOUNT_ID:-}" ] || [ -z "${R2_ACCESS_KEY_ID:-}" ] || [ -z "${R2_SECRET_ACCESS_KEY:-}" ] || [ -z "${R2_BUCKET:-}" ]; then
    log "CHYBA: chybí R2_ACCOUNT_ID / R2_ACCESS_KEY_ID / R2_SECRET_ACCESS_KEY / R2_BUCKET – záloha přeskočena."
    return 1
  fi
  case "${BACKUP_AGE_RECIPIENT:-}" in
    age1*) ;;
    *) log "CHYBA: BACKUP_AGE_RECIPIENT chybí nebo nezačíná age1… – záloha přeskočena (nešifrované se nenahrává)."; return 1 ;;
  esac
  export AWS_ACCESS_KEY_ID="$R2_ACCESS_KEY_ID" AWS_SECRET_ACCESS_KEY="$R2_SECRET_ACCESS_KEY" AWS_DEFAULT_REGION=auto
  endpoint="https://${R2_ACCOUNT_ID}.r2.cloudflarestorage.com"
  name="knihy_db_$(date '+%Y-%m-%d_%H%M').dump.age"
  file="/tmp/$name"

  log "pg_dump | age → $name"
  # Dump se šifruje rovnou v rouře, nešifrovaný soubor na disku nevznikne.
  if ! (set -o pipefail; pg_dump -Fc | age -r "$BACKUP_AGE_RECIPIENT" -o "$file") || [ ! -s "$file" ]; then
    log "CHYBA: pg_dump nebo šifrování selhalo."; rm -f "$file"; return 1
  fi
  log "upload do s3://$R2_BUCKET/db/$name ($(du -h "$file" | cut -f1))"
  if ! aws s3 cp "$file" "s3://$R2_BUCKET/db/$name" --endpoint-url "$endpoint" --only-show-errors; then
    log "CHYBA: upload selhal."; rm -f "$file"; return 1
  fi
  rm -f "$file"

  cutoff=$(date -d "@$(( $(date +%s) - BACKUP_KEEP_DAYS * 86400 ))" '+%Y-%m-%d')
  aws s3 ls "s3://$R2_BUCKET/db/" --endpoint-url "$endpoint" | awk '{print $4}' | while read -r key; do
    d=$(echo "$key" | sed -n 's/^knihy_db_\([0-9-]*\)_.*/\1/p')
    if [ -n "$d" ] && [ "$d" \< "$cutoff" ]; then
      log "mažu starou zálohu $key"
      aws s3 rm "s3://$R2_BUCKET/db/$key" --endpoint-url "$endpoint" --only-show-errors
    fi
  done
  log "hotovo"
}

if [ "${RUN_ONCE:-0}" = "1" ]; then
  do_backup; exit $?
fi

log "Záloha poběží denně v ${BACKUP_HOUR}:00 ($(date +%Z))."
while true; do
  now=$(date +%s)
  target=$(date -d "$(date '+%Y-%m-%d') ${BACKUP_HOUR}:00:00" +%s)
  [ "$target" -le "$now" ] && target=$((target + 86400))
  sleep $((target - now))
  do_backup || true
  sleep 60
done
