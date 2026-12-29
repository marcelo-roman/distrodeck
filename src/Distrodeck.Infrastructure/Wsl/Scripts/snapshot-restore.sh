name=${ENTRY##*/}
parent=${ENTRY%/*}
if [ "$PLACE" = original ]; then target=$parent
else
  target=$HOME/$RESTORED/$STAMP
  mkdir -p "$target" || exit 1
fi
if [ "$TYPE" = folder ]; then
  restic restore "$ID:$ENTRY" --no-lock --target "$target/$name" >/dev/null
else
  pattern=$(printf %s "$name" | sed 's/[][*?\\]/\\&/g')
  restic restore "$ID:${parent:-/}" --no-lock --target "$target" --include "/$pattern" >/dev/null
fi
check $?
[ -e "$target/$name" ] || exit 1
printf '%s\n' "$target/$name"
