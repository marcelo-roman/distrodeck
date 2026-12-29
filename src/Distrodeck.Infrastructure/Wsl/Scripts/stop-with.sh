stop_with() {
  # shellcheck disable=SC2059 # the first argument is one of the messages
  printf "$@" >&2
  echo >&2
  exit 1
}
