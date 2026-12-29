snapshot() {
  read -r uptime _ < /proc/uptime
  echo "@ $uptime"
  cat /proc/[0-9]*/stat 2>/dev/null
}
ticks=$(getconf CLK_TCK 2>/dev/null || echo 100)
bytes=$(cat /proc/[0-9]*/status 2>/dev/null | awk '/^RssAnon:/ { total += $2 } END { printf "%.0f", total * 1024 }')

{ snapshot; sleep 1; snapshot; } | awk -v bytes="$bytes" -v hz="$ticks" '
  /^@/ { phase++; time[phase] = $2; next }
  { sub(/^.*\) /, ""); used[phase] += $12 + $13 + $14 + $15 }
  END {
    cores = (used[2] - used[1]) / hz / (time[2] - time[1]) * 1000
    printf "%s\t%.0f\n", bytes, (cores > 0) ? cores : 0
  }'
