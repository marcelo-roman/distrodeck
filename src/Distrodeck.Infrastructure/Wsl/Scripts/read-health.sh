if timeout 8 getent hosts microsoft.com >/dev/null 2>&1; then echo dns=ok; else echo dns=fail; fi
if [ -d /run/systemd/system ]; then
  echo systemd=on
  echo "failed=$(systemctl --failed --plain --no-legend 2>/dev/null | awk '{ printf "%s ", $1 }')"
else
  echo systemd=off
fi
if ls /proc/sys/fs/binfmt_misc/WSLInterop* >/dev/null 2>&1; then echo interop=on; else echo interop=off; fi
if ! command -v docker >/dev/null 2>&1; then echo docker=none
elif timeout 8 docker info >/dev/null 2>&1; then echo docker=ok
else echo docker=down; fi
echo "watches=$(cat /proc/sys/fs/inotify/max_user_watches 2>/dev/null)"
echo "disk=$(df -P / | awk 'NR == 2 { print $5 + 0 }')"
echo "mnt=$(for p in /proc/[0-9]*; do
  folder=$(readlink "$p/cwd" 2>/dev/null)
  case $folder in "" | */AppData/* | */"Program Files"*) continue ;; esac
  is_on_windows "$folder" || continue
  if grep -qxE 'node|dotnet|java|python3?|go|cargo|php|ruby|MainThread' "$p/comm" 2>/dev/null; then echo "$folder"; fi
done | sort -u | head -n 3 | tr '\n' ' ')"
echo "epoch=$(date +%s)"
