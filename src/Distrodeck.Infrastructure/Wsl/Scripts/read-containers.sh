answered=
run() {
  rows=$(timeout 10 "$2" ps -a --format "$1|{{.Names}}|{{.State}}|{{.Status}}|{{.Image}}" 2>/dev/null </dev/null) || return
  answered=1
  if [ -n "$rows" ]; then printf '%s\n' "$rows"; fi
}
each_engine
[ -n "$answered" ]
