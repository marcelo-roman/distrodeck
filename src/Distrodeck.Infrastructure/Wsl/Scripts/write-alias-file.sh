set -e
[ -z "$OTHER" ] || stop_with "$SAY_NO_ALIASES" "$OTHER"
mkdir -p "$(dirname "$ALIASES")"
new=$(mktemp "$ALIASES.XXXXXX")
trap 'rm -f "$new"' EXIT
case ${S##*/} in
  fish) printf %s "$CONTENT" | base64 -d | to_fish > "$new" ;;
  *) printf %s "$CONTENT" | base64 -d > "$new" ;;
esac
"$S" -n "$new"
[ ! -e "$ALIASES" ] || cp -p "$ALIASES" "$ALIASES.previous"
chmod 644 "$new"
mv "$new" "$ALIASES"
if [ -n "$RC" ] && ! grep -qsF "$(basename "$ALIASES")" "$RC"; then
  printf '\n# Aliases managed by the Distrodeck app\n[ -r %s ] && . %s\n' "$ALIASES" "$ALIASES" >> "$RC"
fi
