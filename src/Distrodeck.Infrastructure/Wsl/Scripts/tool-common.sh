is_musl() { [ "$MANAGER" = apk ]; }

comes_from_packages() {
  case $TOOL in
    docker | podman | git | gcc | psql | jq | tmux | zsh | nvim | rg) return 0 ;;
    node | aws) is_musl ;;
    *) return 1 ;;
  esac
}

packages_of() {
  case $TOOL:$MANAGER in
    docker:apk) echo docker docker-cli-buildx docker-cli-compose ;;
    docker:*) echo docker docker-buildx docker-compose ;;
    gcc:apt) echo build-essential ;;
    gcc:pacman) echo base-devel ;;
    gcc:apk) echo build-base ;;
    gcc:*) echo gcc gcc-c++ make ;;
    psql:apt | psql:apk) echo postgresql-client ;;
    psql:pacman) echo postgresql-libs ;;
    psql:*) echo postgresql ;;
    nvim:*) echo neovim ;;
    rg:*) echo ripgrep ;;
    node:apk) echo nodejs npm ;;
    aws:apk) echo aws-cli ;;
    *) echo "$TOOL" ;;
  esac
}

is_docker_from_its_site() { [ -r /etc/os-release ] && ( . /etc/os-release; case $ID in ubuntu | debian | fedora | rhel | centos | raspbian) exit 0 ;; *) exit 1 ;; esac ); }
