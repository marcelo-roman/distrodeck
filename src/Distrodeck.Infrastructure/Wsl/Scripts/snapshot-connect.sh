message=$(restic cat config 2>&1 >/dev/null)
code=$?
if [ $code = 10 ]; then
  restic init >/dev/null
  code=$?
else
  printf '%s\n' "$message" >&2
fi
check $code
