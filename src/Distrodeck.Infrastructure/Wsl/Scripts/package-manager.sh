if command -v apt-get >/dev/null 2>&1; then MANAGER=apt
elif command -v dnf >/dev/null 2>&1; then MANAGER=dnf
elif command -v pacman >/dev/null 2>&1; then MANAGER=pacman
elif command -v zypper >/dev/null 2>&1; then MANAGER=zypper
elif command -v apk >/dev/null 2>&1; then MANAGER=apk
else MANAGER=
fi

run() {
  printf '\033[90m> %s\033[0m\n' "$*"
  "$@"
}

fail() {
  # shellcheck disable=SC2059 # the first argument is one of the messages
  printf '\033[31m✗ %s\033[0m\n' "$(printf "$@")" >&2
  exit 1
}

done_with() { printf '\033[32m✓ %s\033[0m\n' "$*"; }

refresh_packages() {
  case $MANAGER in
    apt) run apt-get update ;;
    dnf) run dnf -q makecache ;;
    pacman) run pacman -Sy --noconfirm ;;
    zypper) run zypper --non-interactive refresh ;;
    apk) run apk update ;;
    *) fail "$SAY_NO_MANAGER" ;;
  esac
}

install_packages() {
  case $MANAGER in
    apt) refresh_packages && run env DEBIAN_FRONTEND=noninteractive apt-get install -y "$@" ;;
    dnf) run dnf install -y "$@" ;;
    # Arch does not support installing a package without updating the others.
    pacman) run pacman -Syu --needed --noconfirm "$@" ;;
    zypper) run zypper --non-interactive install "$@" ;;
    apk) run apk add "$@" ;;
    *) fail "$SAY_NO_MANAGER" ;;
  esac
}
