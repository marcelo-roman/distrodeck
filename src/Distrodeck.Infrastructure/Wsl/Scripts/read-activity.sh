folder=$(mktemp -d) || exit 1
trap 'rm -rf "$folder"' EXIT
trap 'exit 1' HUP INT TERM PIPE # sh only cleans up on its own way out
tab=$(printf '\t')
page=$(getconf PAGESIZE 2>/dev/null || echo 4096)
ticks=$(getconf CLK_TCK 2>/dev/null || echo 100)

# The kernel already counts what each container uses. Asking the engine for it takes two seconds, so it is only for the ones not found here.
run() { timeout 5 "$2" ps --no-trunc --format "$1$tab{{.ID}}$tab{{.Names}}$tab{{.Image}}" 2>/dev/null </dev/null; }
each_engine > "$folder/containers" &
set --
for group in $(find /sys/fs/cgroup -type d 2>/dev/null | grep -E '(docker|libpod)[-/][0-9a-f]{64}(\.scope)?$'); do
  if [ -f "$group/cpu.stat" ] && [ -f "$group/memory.current" ]; then set -- "$@" "$group/cpu.stat" "$group/memory.current" "$group/memory.stat"; fi
done

snapshot() {
  read -r uptime _ < /proc/uptime
  echo "@ $uptime"
  cat /proc/[0-9]*/stat 2>/dev/null
}
count_containers() {
  read -r uptime _ < /proc/uptime
  echo "@ $uptime"
  if [ $# -gt 0 ]; then grep -HE '^(usage_usec|inactive_file|[0-9]+$)' "$@" 2>/dev/null; fi
}
{ snapshot; count_containers "$@" > "$folder/before"; sleep 0.5 2>/dev/null || sleep 1; snapshot; count_containers "$@" > "$folder/after"; } > "$folder/stat"

# Processes of containers are counted with their container.
grep -HE 'docker|containerd-|kubepods|libpod' /proc/[0-9]*/cgroup 2>/dev/null | grep -vE 'docker\.service|containerd\.service|docker\.socket' | cut -d / -f 3 > "$folder/inside"

awk -v page="$page" -v hz="$ticks" -v self="$$" '
  FILENAME ~ /inside$/ { inside[$1]; next }
  /^@/ { phase++; time[phase] = $2; next }
  {
    pid = $1; name = $0; rest = $0
    sub(/^[0-9]+ \(/, "", name); sub(/\) [A-Za-z] [-0-9].*$/, "", name); gsub(/\t/, " ", name)
    sub(/^.*\) /, "", rest); split(rest, f, " ")
    used = f[12] + f[13]
    if (phase == 1) { before[pid] = used; next }
    if (f[22] + 0 == 0 || pid in inside || !(pid in before) || pid == self) next
    cores = (used - before[pid]) / hz / (time[2] - time[1]) * 1000
    printf "%s\t%.0f\t%.0f\t%s\n", pid, f[22] * page, cores, name
  }' "$folder/inside" "$folder/stat" > "$folder/all"
{ sort -t "$tab" -k2,2nr "$folder/all" | head -300; sort -t "$tab" -k3,3nr "$folder/all" | head -50; } | awk -F "$tab" '!seen[$1]++' > "$folder/list"

set --
while IFS="$tab" read -r pid _; do
  set -- "$@" "/proc/$pid/cmdline"
  if cd -P "/proc/$pid/cwd" 2>/dev/null; then printf 'cwd\t%s\t%s\n' "$pid" "$PWD"; fi
done < "$folder/list" > "$folder/details"
cd /
cut -f 1 "$folder/list" | sed 's#^#/proc/#' | xargs stat -c "user$tab%n$tab%U" 2>/dev/null | sed "s#$tab/proc/#$tab#" >> "$folder/details"
head -v -c 600 "$@" /dev/null 2>/dev/null | tr '\000\t' '  ' > "$folder/lines"

awk -F "$tab" '
  FILENAME ~ /details$/ { if ($1 == "cwd") cwd[$2] = $3; else user[$2] = $3; next }
  FILENAME ~ /lines$/ {
    if ($0 ~ /^==> \/.* <==$/) { split($0, part, "/"); pid = part[3]; next }
    line[pid] = line[pid] (line[pid] == "" ? "" : " ") $0; next
  }
  $1 in user { printf "%s\t%s\t%s\t%s\t%s\t%s\t%s\n", $1, $4, user[$1], $2, $3, cwd[$1], line[$1] }' "$folder/details" "$folder/lines" "$folder/list"

wait
LC_ALL=C awk -v missing="$folder/missing" '
  function group_of(path) { return match(path, /[0-9a-f]+(\.scope)?\/[a-z.]+:/) ? substr(path, RSTART, 64) : "" }
  FNR == 1 { file++ }
  file < 3 && /^@/ { time[file] = $2; next }
  file < 3 {
    id = group_of($0); value = $0; sub(/^.*[: ]/, "", value)
    if ($0 ~ /cpu\.stat:usage_usec/) cpu[file, id] = value
    else if ($0 ~ /memory\.current:/) memory[id] = value
    else if ($0 ~ /memory\.stat:inactive_file/) cache[id] = value
    next
  }
  {
    split($0, field, "\t"); id = field[2]
    if (!((2, id) in cpu)) { print field[1] > missing; next }
    share = ((1, id) in cpu) ? (cpu[2, id] - cpu[1, id]) / 10000 / (time[2] - time[1]) : 0
    printf "#%s\t%s\t%.0f\t%.2f%%\t%s\n", field[1], field[3], memory[id] - cache[id], share, field[4]
  }' "$folder/before" "$folder/after" "$folder/containers"
run() {
  if grep -qx "$1" "$folder/missing" 2>/dev/null; then timeout 10 "$2" stats --no-stream --format "#$1$tab{{.Name}}$tab{{.MemUsage}}$tab{{.CPUPerc}}" 2>/dev/null </dev/null; fi
}
each_engine
true
