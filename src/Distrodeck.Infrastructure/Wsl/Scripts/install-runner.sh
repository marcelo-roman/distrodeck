mkdir -p ~/.local/bin
{
  cat <<'RUNNER'
#!/bin/sh
# Used by the Distrodeck app: runs the base64 command it receives and keeps the terminal open.
command=$(printf %s "$1" | base64 -d)
RUNNER
  printf %s "$DETECT_SHELL" | base64 -d
  cat <<'RUNNER'
printf '\033[90m> %s\033[0m\n' "$command"
exec "$S" "$FLAGS" "$command
exec $S -i"
RUNNER
} > ~/.local/bin/distrodeck-run
chmod +x ~/.local/bin/distrodeck-run
