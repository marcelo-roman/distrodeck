is_rolling_suse() { grep -qE '^ID="?opensuse-(tumbleweed|slowroll)' /etc/os-release; }

# shellcheck disable=SC2086 # one word for each package
set -- $PACKAGES
if [ $# -gt 0 ]; then
  case $MANAGER in
    apt) run env DEBIAN_FRONTEND=noninteractive apt-get install -y --only-upgrade "$@" ;;
    dnf) run dnf upgrade -y "$@" ;;
    pacman) run pacman -Syu --noconfirm ;; # Arch does not support updating only a part
    zypper) run zypper --non-interactive update "$@" ;;
    apk) run apk add --upgrade "$@" ;;
  esac
else
  case $MANAGER in
    apt) refresh_packages && run env DEBIAN_FRONTEND=noninteractive apt-get dist-upgrade -y ;;
    dnf) run dnf upgrade -y ;;
    pacman) run pacman -Syu --noconfirm ;;
    zypper) if is_rolling_suse; then run zypper --non-interactive dup; else run zypper --non-interactive update; fi ;;
    apk) run apk update && run apk upgrade ;;
    *) fail "$SAY_NO_MANAGER" ;;
  esac
fi || exit 1
done_with "$MANAGER"
