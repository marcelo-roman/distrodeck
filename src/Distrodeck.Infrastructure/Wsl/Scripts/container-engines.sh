each_engine() {
  if command -v docker >/dev/null 2>&1; then
    case $(docker --version 2>/dev/null </dev/null) in *[Pp]odman*) ;; *) run Docker docker ;; esac
  fi
  if command -v podman >/dev/null 2>&1; then run Podman podman; fi
}
