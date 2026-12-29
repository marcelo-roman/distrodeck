NAME=$(printf %s "$NAME" | base64 -d)
[ "$(cat "/proc/$ID/comm" 2>/dev/null)" = "$NAME" ] || stop_with "$SAY_PROCESS_ENDED"
kill "$ID"
