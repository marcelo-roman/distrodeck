RESTIC_VERSION=0.20.0
case $(uname -m) in
  x86_64)
    ARCH=amd64
    RESTIC_HASH=0ccd9fa7885074a24603b051e01bf9bd8b5e45d6a1791e9d9887e9e9372107f7 ;;
  aarch64)
    ARCH=arm64
    RESTIC_HASH=1188daded239bccb5952a01d2ad33e77a0d3dc34f9d9fc1e7fdda618d44938ef ;;
  *) stop_with "$SAY_PROCESSOR" "$(uname -m)" ;;
esac
[ -n "$HOME" ] || exit 1
TOOLS=$HOME/.local/share/distrodeck/bin
mkdir -p "$TOOLS" || exit 1
work=$(mktemp -d /tmp/distrodeck.XXXXXX) || exit 1
trap 'rm -rf "${work:?}"' EXIT

download() {
  if command -v curl >/dev/null 2>&1; then curl -fsSL --retry 2 -o "$3" "$1"; else wget -qO "$3" "$1"; fi || stop_with "$SAY_DOWNLOAD_FAILED" "$1"
  echo "$2  $3" | sha256sum -c >/dev/null 2>&1 || stop_with "$SAY_WRONG_HASH" "$1"
}

if [ "$(cat "$TOOLS/restic.version" 2>/dev/null)" != "$RESTIC_VERSION" ] || [ ! -x "$TOOLS/restic" ]; then
  download "https://github.com/restic/restic/releases/download/v$RESTIC_VERSION/restic_${RESTIC_VERSION}_linux_$ARCH.bz2" "$RESTIC_HASH" "$work/restic.bz2"
  if command -v bunzip2 >/dev/null 2>&1; then bunzip2 -c "$work/restic.bz2" > "$work/restic"
  elif command -v python3 >/dev/null 2>&1; then python3 -c 'import bz2, shutil, sys; shutil.copyfileobj(bz2.open(sys.argv[1]), open(sys.argv[2], "wb"))' "$work/restic.bz2" "$work/restic"
  else echo distrodeck:MissingUnpacker >&2; exit 1; fi || exit 1
  chmod 755 "$work/restic" && mv "$work/restic" "$TOOLS/restic" && echo "$RESTIC_VERSION" > "$TOOLS/restic.version" || exit 1
fi
