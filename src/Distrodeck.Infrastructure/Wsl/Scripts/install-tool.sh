comes_from_packages && exit 0
set -e
DIR=$(printf %s "$DIR" | base64 -d)
if [ "$(id -u)" = 0 ]; then TOOLS=/usr/local/share/distrodeck/tools; else TOOLS=${HOME:?}/.local/share/distrodeck/tools; fi
if [ -z "$DIR" ]; then if [ "$(id -u)" = 0 ]; then DIR=/usr/local/bin; else DIR=$HOME/.local/bin; fi; fi
mkdir -p "$DIR" "$TOOLS"
work=$(mktemp -d "$TOOLS/.new.XXXXXX")
trap 'rm -rf "$work"' EXIT

case $(uname -m) in
  x86_64 | amd64) go_arch=amd64 rust_arch=x86_64 node_arch=x64 lazygit_arch=x86_64 lazydocker_arch=x86_64 ;;
  aarch64 | arm64) go_arch=arm64 rust_arch=aarch64 node_arch=arm64 lazygit_arch=arm64 lazydocker_arch=arm64 ;;
  *) fail "$SAY_PROCESSOR" "$(uname -m)" ;;
esac

get() { curl -fsSL --retry 3 --connect-timeout 15 "$@"; }

download() {
  printf '\033[90m↓ %s\033[0m\n' "$1"
  curl -fL --retry 3 --connect-timeout 15 --progress-bar -o "$2" "$1"
}

check() {
  [ -n "$2" ] || fail "$SAY_NO_HASH" "$(basename "$1")"
  [ "$(sha256sum "$1" | cut -d ' ' -f 1)" = "$2" ] || fail "$SAY_WRONG_HASH" "$(basename "$1")"
  done_with "sha256 $2"
}

unpack() {
  case $1 in
    *.zip) unzip -q "$1" -d "$work/files" ;;
    *) mkdir -p "$work/files"; tar -xzf "$1" -C "$work/files" ;;
  esac
}

# Replaces the program at once, so one that is running goes on with its own copy.
place() {
  install -m 755 "$1" "$DIR/.$2.new"
  mv -f "$DIR/.$2.new" "$DIR/$2"
}

place_unpacked() {
  for name in "$@"; do
    file=$(find "$work/files" -type f -name "$name" | head -n 1)
    [ -n "$file" ] || fail "$SAY_NOT_IN_DOWNLOAD" "$name"
    place "$file" "$name"
  done
}

# The API of GitHub gives, for each file, its hash and then its address.
from_github() {
  repository=$1 pattern=$2
  shift 2
  get "https://api.github.com/repos/$repository/releases/latest" | tr ',' '\n' > "$work/release.json" || fail "$SAY_GITHUB"
  found=$(sed -n 's/.*"\(digest\|browser_download_url\)": *"\(sha256:\)\{0,1\}\([^"]*\)".*/\1 \3/p' "$work/release.json" |
    awk '$1 == "digest" { hash = $2 } $1 == "browser_download_url" { print $2, hash; hash = "" }' | grep -E "/$pattern " | head -n 1)
  [ -n "$found" ] || fail "$SAY_NO_FILE" "$repository"
  file=$work/$(basename "${found% *}")
  download "${found% *}" "$file"
  check "$file" "${found#* }"
  case $file in
    *.zip | *.tar.gz) unpack "$file"; place_unpacked "$@" ;;
    *) place "$file" "$1" ;;
  esac
}

place_folder() {
  folder=$1 name=$2
  shift 2
  rm -rf "$TOOLS/$name.old"
  [ ! -e "$TOOLS/$name" ] || mv "$TOOLS/$name" "$TOOLS/$name.old"
  mv "$folder" "$TOOLS/$name"
  rm -rf "$TOOLS/$name.old"
  for program in "$@"; do ln -sfn "$TOOLS/$name/bin/$program" "$DIR/$program"; done
}

add_to_profile() {
  case ${S##*/} in
    fish) file=${ALIASES%/*}/distrodeck.fish line=$2 ;;
    *) file=$RC line=$1 ;;
  esac
  mkdir -p "$(dirname "$file")"
  grep -qsxF "$line" "$file" || printf '\n%s\n' "$line" >> "$file"
}

ensure_path() {
  [ "$DIR" = "$HOME/.local/bin" ] || return 0
  # shellcheck disable=SC2016 # the shell of the user expands it
  current=$(timeout -k 2 10 setsid "$S" -lic 'printf "\n@@%s\n" "$PATH"' 2>/dev/null </dev/null | sed -n 's/^@@//p' | tail -n 1 | tr ' ' ':')
  case :$current: in *":$HOME/.local/bin:"*) return 0 ;; esac
  # shellcheck disable=SC2016
  add_to_profile 'export PATH="$HOME/.local/bin:$PATH"' 'set -gx PATH $HOME/.local/bin $PATH'
}

musl='' libc=gnu
if is_musl; then musl=-musl libc=musl; fi
case $TOOL in
  k9s) from_github derailed/k9s "k9s_Linux_$go_arch\.tar\.gz" k9s ;;
  k3d) from_github k3d-io/k3d "k3d-linux-$go_arch" k3d ;;
  lazygit) from_github jesseduffield/lazygit "lazygit_[0-9.]*_linux_$lazygit_arch\.tar\.gz" lazygit ;;
  lazydocker) from_github jesseduffield/lazydocker "lazydocker_[0-9.]*_Linux_$lazydocker_arch\.tar\.gz" lazydocker ;;
  fzf) from_github junegunn/fzf "fzf-[0-9.]*-linux_$go_arch\.tar\.gz" fzf ;;
  zoxide) from_github ajeetdsouza/zoxide "zoxide-[0-9.]*-$rust_arch-unknown-linux-musl\.tar\.gz" zoxide ;;
  starship) from_github starship/starship "starship-$rust_arch-unknown-linux-musl\.tar\.gz" starship ;;
  gh) from_github cli/cli "gh_[0-9.]*_linux_$go_arch\.tar\.gz" gh ;;
  uv) from_github astral-sh/uv "uv-$rust_arch-unknown-linux-$libc\.tar\.gz" uv uvx ;;
  bun)
    variant=
    if [ "$node_arch" = x64 ] && ! grep -qw avx2 /proc/cpuinfo; then variant=-baseline; fi
    from_github oven-sh/bun "bun-linux-$(echo "$node_arch" | sed s/arm64/aarch64/)$musl$variant\.zip" bun
    ln -sfn bun "$DIR/bunx"
    ;;
  kubectl)
    address=https://dl.k8s.io/release/$(get https://dl.k8s.io/release/stable.txt)/bin/linux/$go_arch/kubectl
    download "$address" "$work/kubectl"
    check "$work/kubectl" "$(get "$address.sha256")"
    place "$work/kubectl" kubectl
    ;;
  helm)
    version=$(curl -fsSI https://github.com/helm/helm/releases/latest | tr -d '\r' | sed -n 's#^[Ll]ocation: .*/tag/##p')
    address=https://get.helm.sh/helm-$version-linux-$go_arch.tar.gz
    download "$address" "$work/helm.tar.gz"
    check "$work/helm.tar.gz" "$(get "$address.sha256sum" | cut -d ' ' -f 1)"
    unpack "$work/helm.tar.gz"
    place_unpacked helm
    ;;
  terraform)
    version=$(curl -fsSI https://github.com/hashicorp/terraform/releases/latest | tr -d '\r' | sed -n 's#^[Ll]ocation: .*/tag/v##p')
    address=https://releases.hashicorp.com/terraform/$version/terraform_${version}
    download "${address}_linux_$go_arch.zip" "$work/terraform.zip"
    check "$work/terraform.zip" "$(get "${address}_SHA256SUMS" | sed -n "s/ .*_linux_$go_arch\.zip$//p")"
    unpack "$work/terraform.zip"
    place_unpacked terraform
    ;;
  aws)
    download "https://awscli.amazonaws.com/awscli-exe-linux-$(uname -m).zip" "$work/aws.zip" # its authors publish no hash
    unpack "$work/aws.zip"
    "$work/files/aws/install" --update --install-dir "$(dirname "$DIR")/aws-cli" --bin-dir "$DIR"
    ;;
  go)
    get 'https://go.dev/dl/?mode=json' | tr -d ' \n' | tr '{' '\n' > "$work/go.json"
    found=$(sed -n "s/.*\"filename\":\"\(go[0-9.]*\.linux-$go_arch\.tar\.gz\)\".*\"sha256\":\"\([0-9a-f]*\)\".*/\1 \2/p" "$work/go.json" | head -n 1)
    [ -n "$found" ] || fail "$SAY_NO_FILE" go
    download "https://go.dev/dl/${found% *}" "$work/go.tar.gz"
    check "$work/go.tar.gz" "${found#* }"
    unpack "$work/go.tar.gz"
    place_folder "$work/files/go" go go gofmt
    ;;
  node)
    version=$(get https://nodejs.org/dist/index.json | tr '{' '\n' | grep '"lts":"' | head -n 1 | sed 's/.*"version":"\([^"]*\)".*/\1/')
    name=node-$version-linux-$node_arch
    download "https://nodejs.org/dist/$version/$name.tar.gz" "$work/node.tar.gz"
    check "$work/node.tar.gz" "$(get "https://nodejs.org/dist/$version/SHASUMS256.txt" | sed -n "s/  $name\.tar\.gz$//p")"
    unpack "$work/node.tar.gz"
    # What the user installs with npm stays outside of this folder, which the next version replaces.
    # shellcheck disable=SC2016 # npm expands it
    [ "$(id -u)" = 0 ] || echo 'prefix=${HOME}/.local' > "$work/files/$name/lib/node_modules/npm/npmrc"
    place_folder "$work/files/$name" node node npm npx
    ;;
  dotnet)
    get https://dot.net/v1/dotnet-install.sh -o "$work/dotnet-install.sh"
    if [ "$(id -u)" = 0 ]; then folder=/usr/share/dotnet; else folder=$HOME/.dotnet; fi
    bash "$work/dotnet-install.sh" --channel LTS --install-dir "$folder"
    ln -sfn "$folder/dotnet" "$DIR/dotnet"
    # shellcheck disable=SC2016 # the shell of the user expands it
    [ "$(id -u)" = 0 ] || add_to_profile 'export DOTNET_ROOT="$HOME/.dotnet" PATH="$PATH:$HOME/.dotnet/tools"' 'set -gx DOTNET_ROOT $HOME/.dotnet; set -gx PATH $PATH $HOME/.dotnet/tools'
    ;;
  rust)
    address=https://static.rust-lang.org/rustup/dist/$rust_arch-unknown-linux-$libc/rustup-init
    download "$address" "$work/rustup-init"
    check "$work/rustup-init" "$(get "$address.sha256" | cut -d ' ' -f 1)"
    chmod 755 "$work/rustup-init"
    "$work/rustup-init" -y
    ;;
  claude)
    get https://claude.ai/install.sh -o "$work/claude.sh"
    bash "$work/claude.sh"
    ;;
  *) exit 1 ;;
esac
[ "$(id -u)" = 0 ] || ensure_path
done_with "$TOOL"
