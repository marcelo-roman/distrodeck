ended='' refused=''
for process in $PROCESSES; do
  id=${process%%:*}
  name=$(printf %s "${process#*:}" | base64 -d)
  # The number may belong to another process by now.
  [ "$(cat "/proc/$id/comm" 2>/dev/null)" = "$name" ] || continue
  if kill "$id"; then ended=1; else refused=1; fi
done
[ -z "$refused" ] || exit 1
[ -n "$ended" ] || stop_with "$SAY_PROCESS_ENDED"
