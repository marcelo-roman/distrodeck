fail() { echo "distrodeck:$1" >&2; exit 1; }
[ -n "$HOME" ] || exit 1
umask 077
DATA=$HOME/.local/share/distrodeck
TOOLS=$DATA/bin
folder=$(wslpath -u "$LOCATION" 2>/dev/null)
[ -d "$folder" ] || fail FolderNotFound
export RESTIC_PASSWORD RESTIC_PROGRESS_FPS=0.5 RESTIC_REPOSITORY="${folder%/}/distrodeck"

restic() { "$TOOLS/restic" "$@"; }

check() {
  case $1 in
    0) ;;
    10) fail RepositoryNotFound ;;
    11) fail Locked ;;
    12) fail WrongPassword ;;
    *) exit "$1" ;;
  esac
}
