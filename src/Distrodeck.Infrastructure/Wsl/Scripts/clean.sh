[ -n "$HOME" ] || exit 1
ITEM=$(printf %s "$ITEM" | base64 -d)
case $ITEM in
  npm) rm -rf ~/.npm/_cacache ;;
  nuget) rm -rf ~/.nuget/packages ;;
  go-build) rm -rf ~/.cache/go-build ;;
  go-mod) chmod -R u+w ~/go/pkg/mod && rm -rf ~/go/pkg/mod ;;
  pip) rm -rf ~/.cache/pip ;;
  uv) rm -rf ~/.cache/uv ;;
  yarn) rm -rf ~/.cache/yarn ;;
  bun) rm -rf ~/.bun/install/cache ;;
  gradle) rm -rf ~/.gradle/caches ;;
  apt) apt-get clean ;;
  journal) journalctl --vacuum-size=50M ;;
  docker-build) docker builder prune -f ;;
  docker-images) docker image prune -f ;;
  zone-identifier) find ~ -xdev -name '.?*' -prune -o -name node_modules -prune -o -type f -name '*:Zone.Identifier' -exec rm -f {} + ;;
  node_modules:*)
    root=$(readlink -f "$ROOT")
    project=$(readlink -f "$ROOT/${ITEM#node_modules:}")
    [ -n "$root" ] || exit 1
    case $project in "$root"/?*) ;; *) stop_with "$SAY_NOT_A_PROJECT" "$ITEM" ;; esac
    [ -f "$project/package.json" ] && [ -d "$project/node_modules" ] && [ ! -L "$project/node_modules" ] || stop_with "$SAY_NOT_A_PROJECT" "$ITEM"
    rm -rf "$project/node_modules"
    ;;
  *) exit 1 ;;
esac
