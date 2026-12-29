command=$(printf %s "$COMMAND" | base64 -d)
[ -n "$command" ] || exec "$S" -l
printf '\033[90m> %s\033[0m\n' "$command"
exec "$S" "$FLAGS" "$command"
