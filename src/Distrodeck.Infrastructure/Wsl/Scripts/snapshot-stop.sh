[ -n "$HOME" ] || exit 1
parent=$(cat "$HOME/.local/share/distrodeck/restic.pid" 2>/dev/null) || exit 0
for p in /proc/[0-9]*; do
  [ "$(cat "$p/comm" 2>/dev/null)" = restic ] || continue
  if grep -qx "PPid:	$parent" "$p/status" 2>/dev/null; then kill -INT "${p#/proc/}"; fi
done
true
