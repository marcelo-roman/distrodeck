[ -n "$HOME" ] || exit 1
folder() {
  if [ -d "$2" ]; then printf '%s\t%s\n' "$1" "$(du -sk "$2" 2>/dev/null | awk '{ printf "%.0f", $1 * 1024 }')"; fi
}
df -Pk / | awk 'NR == 2 { printf "used\t%.0f\n", $3 * 1024 }'

folder npm ~/.npm/_cacache &
folder nuget ~/.nuget/packages &
folder go-build ~/.cache/go-build &
folder go-mod ~/go/pkg/mod &
folder pip ~/.cache/pip &
folder uv ~/.cache/uv &
folder yarn ~/.cache/yarn &
folder bun ~/.bun/install/cache &
folder gradle ~/.gradle/caches &
folder apt /var/cache/apt/archives &
folder journal /var/log/journal &
wait

find ~ -xdev -name '.?*' -prune -o -name node_modules -prune -o -type f -name '*:Zone.Identifier' -print0 2>/dev/null |
  xargs -0 -r du -k 2>/dev/null | awk '{ sum += $1 } END { if (NR) printf "zone-identifier\t%.0f\n", sum * 1024 }'

if command -v docker >/dev/null 2>&1; then
  timeout 20 docker system df --format '{{.Type}}	{{.Reclaimable}}' 2>/dev/null | sed -n 's/^Build Cache/docker-build/p'
  timeout 20 docker images -f dangling=true --format 'docker-images	{{.Size}}' 2>/dev/null
fi

cd "$ROOT" 2>/dev/null || exit 0
find . -name '.?*' -prune -o -type d -name node_modules -prune -print 2>/dev/null | while IFS= read -r modules; do
  project=${modules%/node_modules}
  [ -f "$project/package.json" ] || continue
  recent=$(find "$project" \( -name node_modules -o -name .git \) -prune -o -type f -mtime "-$IDLE_DAYS" -print 2>/dev/null | head -n 1)
  [ -n "$recent" ] || folder "node_modules:${project#./}" "$modules"
done
true
