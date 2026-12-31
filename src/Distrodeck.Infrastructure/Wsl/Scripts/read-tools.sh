interactive_path=$(timeout -k 2 10 setsid "$S" -lic 'printf "\n@@%s\n" "$PATH"' 2>/dev/null </dev/null | sed -n 's/^@@//p' | tail -n 1)
case ${S##*/} in fish) interactive_path=$(printf %s "$interactive_path" | tr ' ' ':') ;; esac
[ -z "$interactive_path" ] || PATH=$interactive_path
PATH=$(printf '%s\n' "$PATH" | tr ':' '\n' | while IFS= read -r entry; do is_on_windows "$entry" || printf '%s:' "$entry"; done)$HOME/.local/bin
cd ~ || exit 1

part_after() {
  rest=${1#*"$2"}
  printf %s "${rest%%/*}"
}

find_origin() {
  origin=user
  real=$(readlink -f "$1")
  case $real in
    */docker-desktop/*) origin="Docker Desktop" update= ;;
    "$HOME"/.nvm/*) origin=nvm update="nvm install --lts --reinstall-packages-from=current && nvm alias default 'lts/*'" ;;
    "$HOME"/*/node_modules/*)
      origin=npm package=$(part_after "$real" /node_modules/)
      case $package in @*) package=$package/$(part_after "$real" "/node_modules/$package/") ;; esac
      update="npm i -g $package@latest"
      ;;
    "$HOME"/.cargo/bin/rustup) origin=rustup update="rustup update stable" ;;
    "$HOME"/.cargo/bin/*) origin=cargo update= ;;
    "$HOME"/.local/share/uv/tools/*) origin=uv update="uv tool upgrade $(part_after "$real" /uv/tools/)" ;;
    "$HOME"/go/bin/*) origin="go install" ;;
    "$HOME"/.dotnet/tools/*) origin="dotnet tool" update="dotnet tool update -g ${1##*/}" ;;
    "$HOME"/*) ;;
    /home/linuxbrew/*) origin=Homebrew update="brew upgrade $(part_after "$real" /Cellar/)" ;;
    /snap/* | /usr/bin/snap) origin=snap update= ;;
    /usr/local/* | /opt/*) origin=shared ;;
    *) origin=system update= ;;
  esac
}

tool() {
  path=$(command -v "${2%% *}" 2>/dev/null)
  case $path in /*) ;; *) return ;; esac
  update=$3
  find_origin "$path"
  version=$(timeout 10 $2 2>/dev/null </dev/null | sed 's/\x1b\[[0-9;]*m//g' | grep -oE '[0-9]+\.[0-9]+[0-9A-Za-z.+_-]*' | head -n 1)
  printf '%s\t%s\t%s\t%s\t%s\n' "$1" "$version" "$origin" "$update" "$path"
}

tool docker "docker --version" &
tool podman "podman --version" &
tool kubectl "kubectl version --client" &
tool helm "helm version --short" &
tool k9s "k9s version -s" &
tool k3d "k3d version" &
tool argocd "argocd version --client --short" &
tool node "node -v" &
tool npm "npm -v" &
tool pnpm "pnpm -v" &
tool bun "bun --version" &
tool uv "uv --version" &
wait
tool go "go version" &
tool dotnet "dotnet --version" &
tool rust "rustc --version" "rustup update stable" &
tool gcc "gcc --version" &
tool python "python3 --version" &
tool terraform "terraform version" &
tool aws "aws --version" &
tool oci "oci --version" &
tool doctl "doctl version" &
tool gh "gh --version" &
tool psql "psql --version" &
tool checkov "checkov --version" &
wait
tool git "git --version" &
tool lazygit "lazygit --version" &
tool lazydocker "lazydocker --version" &
tool fzf "fzf --version" &
tool zoxide "zoxide --version" &
tool starship "starship --version" &
tool rg "rg --version" &
tool jq "jq --version" &
tool tmux "tmux -V" &
tool nvim "nvim --version" &
tool zsh "zsh --version" &
tool claude "claude --version" "claude update" &
tool sous "sous version" "sous update" &
wait
tool mkcert "mkcert -version" &
tool ngrok "ngrok version" "ngrok update" &
tool fastfetch "fastfetch --version" &
tool goose "goose -version" "go install github.com/pressly/goose/v3/cmd/goose@latest" &
tool gopls "gopls version" "go install golang.org/x/tools/gopls@latest" &
tool dotnet-ef "dotnet-ef --version" &
wait

if command -v apt-mark >/dev/null 2>&1; then
  apt-mark showmanual 2>/dev/null | xargs -r dpkg-query -W -f '${Package}\t${Version}\tpackage\t\t\n' 2>/dev/null
elif command -v pacman >/dev/null 2>&1; then
  pacman -Qe | awk '{ print $1 "\t" $2 "\tpackage\t\t" }'
elif command -v apk >/dev/null 2>&1; then
  apk info -v 2>/dev/null | sed -n 's/^\(.*\)-\([0-9][^-]*-r[0-9]*\)$/\1\t\2\tpackage\t\t/p' | while IFS= read -r line; do
    if grep -qxF "$(printf %s "$line" | cut -f 1)" /etc/apk/world; then printf '%s\n' "$line"; fi
  done
elif command -v dnf >/dev/null 2>&1; then
  dnf -q repoquery --userinstalled --qf '%{name}|%{version}-%{release}\n' 2>/dev/null </dev/null | awk -F '|' 'NF == 2 { print $1 "\t" $2 "\tpackage\t\t" }'
fi
true
