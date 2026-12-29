OWNER_HOME=$(printf %s "$OWNER_HOME" | base64 -d)

add_missing() {
  command -v "$1" >/dev/null 2>&1 || missing="$missing $2"
}

list_missing() {
  missing=
  add_missing curl curl
  add_missing tar tar
  add_missing gzip gzip
  add_missing find findutils
  add_missing sha256sum coreutils
  [ -e /etc/ssl/certs/ca-certificates.crt ] || [ -e /etc/pki/tls/certs/ca-bundle.crt ] || [ -e /etc/ssl/ca-bundle.pem ] || missing="$missing ca-certificates"
  case $TOOL in
    aws | bun | terraform) add_missing unzip unzip ;;
    k3d | helm) add_missing git git ;;
    claude) if is_musl; then add_missing rg ripgrep; missing="$missing libgcc libstdc++"; fi ;;
    dotnet) missing="$missing $(dotnet_libraries)" ;;
    node) has_library libatomic.so.1 || missing="$missing $(atomic_library)" ;;
    rust) add_missing cc "$(TOOL=gcc; packages_of)" ;;
  esac
  case $TOOL:$MANAGER in
    bun:apk) missing="$missing libgcc libstdc++" ;;
    *:apk) command -v bash >/dev/null 2>&1 || missing="$missing bash" ;;
  esac
}

has_library() { ldconfig -p 2>/dev/null | grep -q "$1"; }

atomic_library() {
  case $MANAGER in
    pacman) echo gcc-libs ;;
    dnf) echo libatomic ;;
    *) echo libatomic1 ;;
  esac
}

dotnet_libraries() {
  case $MANAGER in
    apt) has_library libicuuc || apt-cache pkgnames libicu 2>/dev/null | grep -E '^libicu[0-9]+$' | sort -V | tail -n 1 ;;
    pacman) echo icu ;;
    apk) echo icu-libs icu-data-full libgcc libstdc++ libssl3 zlib ;;
    *) echo libicu ;;
  esac
}

start_docker() {
  owner=$(awk -F: -v home="$OWNER_HOME" '$6 == home { print $1; exit }' /etc/passwd)
  if [ -n "$owner" ] && [ "$owner" != root ]; then
    getent group docker >/dev/null || groupadd docker
    if command -v usermod >/dev/null 2>&1; then run usermod -aG docker "$owner"; else run addgroup "$owner" docker; fi
  fi
  if [ -d /run/systemd/system ]; then run systemctl enable --now docker
  elif command -v rc-update >/dev/null 2>&1; then run rc-update add docker default; run rc-service docker start
  else fail "$SAY_SYSTEMD_OFF"
  fi
}

if comes_from_packages; then
  if [ "$TOOL" = docker ] && is_docker_from_its_site; then
    command -v curl >/dev/null 2>&1 || install_packages curl ca-certificates || exit 1
    script=$(mktemp)
    trap 'rm -f "$script"' EXIT
    run curl -fsSL https://get.docker.com -o "$script" && sh "$script" </dev/null || exit 1
  else
    # shellcheck disable=SC2046 # one word for each package
    install_packages $(packages_of) || exit 1
  fi
  [ "$TOOL" != docker ] || start_docker || exit 1
  done_with "$TOOL"
else
  [ "$TOOL:$MANAGER" != dotnet:apt ] || [ -n "$(apt-cache pkgnames libicu 2>/dev/null)" ] || refresh_packages
  list_missing
  if [ -n "$missing" ]; then
    # shellcheck disable=SC2086 # one word for each package
    set -- $missing
    [ $# -eq 0 ] || install_packages "$@" || exit 1
  fi
fi
true
