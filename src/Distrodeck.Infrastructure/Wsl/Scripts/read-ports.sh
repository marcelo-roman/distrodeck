command -v ss >/dev/null 2>&1 || stop_with "$SAY_NO_IPROUTE"
ip -4 route get 1.1.1.1 2>/dev/null | sed -n 's/.* src \([0-9.]*\).*/=\1/p' | head -n 1
ss -Hltnp | while read -r _ _ _ local _ process; do
  pid=$(printf %s "$process" | sed -n 's/.*pid=\([0-9]*\).*/\1/p')
  name=$(printf %s "$process" | sed -n 's/^users:(("\([^"]*\)".*/\1/p')
  user="" folder=
  if [ -n "$pid" ]; then
    user=$(stat -c %U "/proc/$pid" 2>/dev/null)
    folder=$(readlink "/proc/$pid/cwd" 2>/dev/null)
  fi
  printf '%s\t%s\t%s\t%s\t%s\t%s\n' "${local##*:}" "${local%:*}" "$pid" "$name" "$user" "$folder"
done
if command -v docker >/dev/null 2>&1; then timeout 10 docker ps --format '@{{.Names}}	{{.Ports}}' 2>/dev/null; fi
true
