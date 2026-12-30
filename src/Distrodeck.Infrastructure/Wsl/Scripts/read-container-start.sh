wanted=$(printf %s "$CONTAINER" | base64 -d)
running=$(timeout 10 "$ENGINE" ps --no-trunc --format '{{.ID}} {{.Names}}' </dev/null) || exit 1
printf '%s\n' "$running" | while read -r id name; do
  [ "$name" = "$wanted" ] || continue
  started=$(timeout 10 "$ENGINE" inspect --format '{{.State.StartedAt}}' "$id" </dev/null) || exit 1
  printf '%s %s\n' "$id" "$started"
done
