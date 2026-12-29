LOGIN=$(printf %s "$LOGIN" | base64 -d)
file=${WSL_CONF:-/etc/wsl.conf}
[ -f "$file" ] || : > "$file" || exit 1
edited=$(awk -v login="$LOGIN" '
  function write() { if (!written) print "default=" login; written = 1 }
  /^[ \t]*\[/ { if (inside) write(); inside = /^[ \t]*\[user\]/ }
  inside && /^[ \t]*default[ \t]*=/ { write(); next }
  { print }
  END { if (!written && !inside) print "[user]"; write() }' "$file") || exit 1
printf '%s\n' "$edited" > "$file"
