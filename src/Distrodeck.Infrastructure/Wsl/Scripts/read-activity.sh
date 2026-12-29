snapshot() {
  read -r uptime _ < /proc/uptime
  echo "@ $uptime"
  cat /proc/[0-9]*/stat 2>/dev/null
}
list=$(mktemp)
page=$(getconf PAGESIZE 2>/dev/null || echo 4096)
ticks=$(getconf CLK_TCK 2>/dev/null || echo 100)

{ snapshot; sleep 1; snapshot; } | awk -v page="$page" -v hz="$ticks" '
  /^@/ { phase++; time[phase] = $2; next }
  {
    pid = $1; name = $0; rest = $0
    sub(/^[0-9]+ \(/, "", name); sub(/\) [A-Za-z] [-0-9].*$/, "", name)
    sub(/^.*\) /, "", rest); split(rest, f, " ")
    used = f[12] + f[13]
    if (phase == 1) { before[pid] = used; next }
    if (f[22] + 0 == 0) next
    cores = (pid in before) ? (used - before[pid]) / hz / (time[2] - time[1]) * 1000 : 0
    printf "%s\t%.0f\t%.0f\t%s\n", pid, f[22] * page, cores, name
  }' > "$list"
tab=$(printf '\t')
{ sort -t "$tab" -k2,2nr "$list" | head -50; sort -t "$tab" -k3,3nr "$list" | head -15; } |
  awk -F "$tab" '!seen[$1]++' | while IFS="$tab" read -r pid bytes cores name; do
    grep -qE 'docker|containerd-|kubepods' "/proc/$pid/cgroup" 2>/dev/null && ! grep -qE 'docker\.service|containerd\.service|docker\.socket' "/proc/$pid/cgroup" && continue
    [ -d "/proc/$pid" ] || continue
    folder=$(readlink "/proc/$pid/cwd" 2>/dev/null)
    line=$(tr '\000\t\n' '   ' < "/proc/$pid/cmdline" 2>/dev/null | cut -c1-200)
    printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\n' "$pid" "$name" "$(stat -c %U "/proc/$pid" 2>/dev/null)" "$bytes" "$cores" "$folder" "$line"
  done
rm -f "$list"
