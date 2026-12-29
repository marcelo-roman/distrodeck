LOGIN=$(printf %s "$LOGIN" | base64 -d)
shell=$(command -v bash || echo /bin/sh)
if ! id "$LOGIN" >/dev/null 2>&1; then
  if command -v useradd >/dev/null 2>&1; then useradd -m -s "$shell" "$LOGIN"; else adduser -D -s "$shell" "$LOGIN"; fi || exit 1
fi
printf '%s:%s\n' "$LOGIN" "$(printf %s "$PASSWORD" | base64 -d)" | chpasswd || exit 1
for group in sudo wheel; do
  if getent group "$group" >/dev/null; then
    if command -v usermod >/dev/null 2>&1; then usermod -aG "$group" "$LOGIN"; else addgroup "$LOGIN" "$group"; fi || exit 1
  fi
done
true
