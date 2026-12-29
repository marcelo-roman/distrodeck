restic unlock >/dev/null 2>&1
databases=${HOME:?}/.local/share/distrodeck/databases
clear_databases() { rm -rf "${HOME:?}/.local/share/distrodeck/databases"; }
clear_databases
trap clear_databases EXIT

docker() { command docker "$@" </dev/null; }

copy_databases() {
  command -v docker >/dev/null 2>&1 && timeout 10 docker info >/dev/null 2>&1 || return 0
  mkdir -p "$databases"
  docker ps -aq | while read -r id; do
    volumes=$(docker inspect -f '{{range .Mounts}}{{if eq .Type "volume"}}{{println .Destination}}{{end}}{{end}}' "$id" | sed '/^$/d')
    [ -n "$volumes" ] || continue
    name=$(docker inspect -f '{{.Name}}' "$id"); name=${name#/}
    image=$(docker inspect -f '{{.Config.Image}}' "$id")
    if [ "$(docker inspect -f '{{.State.Running}}' "$id")" != true ]; then
      n=0
      echo "$volumes" | while IFS= read -r volume; do
        n=$((n + 1))
        docker cp "$id:$volume" - > "$databases/part" </dev/null 2>/dev/null && mv "$databases/part" "$databases/$name-$n.tar" || printf 'skipped\t%s\n' "$name"
      done
      continue
    fi
    case $image in
      *mysql* | *mariadb*)
        docker exec "$id" sh -c 'export MYSQL_PWD="${MYSQL_ROOT_PASSWORD:-$MARIADB_ROOT_PASSWORD}"; exec "$(command -v mariadb-dump || command -v mysqldump)" -uroot --all-databases --single-transaction --routines --events' ;;
      *postgres* | *postgis* | *pgvector* | *timescale*)
        docker exec "$id" sh -c 'export PGPASSWORD="$POSTGRES_PASSWORD"; exec pg_dumpall -U "${POSTGRES_USER:-postgres}"' ;;
      *) false ;;
    esac > "$databases/part" </dev/null 2>/dev/null && mv "$databases/part" "$databases/$name.sql" || printf 'skipped\t%s\n' "$name"
  done
}
copy_databases

echo $$ > "$DATA/restic.pid"
printf '%s\n' "$EXCLUDES" | sed "s#^~#$HOME#" > "$DATA/excludes"
low=$(command -v ionice >/dev/null 2>&1 && echo "ionice -c 3")
set -- backup --json --host "$DISTRIBUTION" --tag distrodeck --one-file-system --exclude-caches --exclude-if-present pyvenv.cfg --exclude-file "$DATA/excludes" "$HOME"
nice -n 15 $low "$TOOLS/restic" "$@"
code=$?
if [ $code = 3 ]; then echo partial; code=0; fi
check $code
