cd "$ROOT" 2>/dev/null || exit 0

hints() {
  if [ -f "$1/package.json" ]; then
    if [ -f "$1/pnpm-lock.yaml" ]; then printf 'runner:pnpm '
    elif [ -f "$1/yarn.lock" ]; then printf 'runner:yarn '
    elif [ -f "$1/bun.lock" ] || [ -f "$1/bun.lockb" ]; then printf 'runner:bun '
    fi
    tr -d '\n' < "$1/package.json" | sed -n 's/.*"scripts"[[:space:]]*:[[:space:]]*{\([^}]*\)}.*/\1/p' | grep -oE '"(dev|start|test|build|lint)"[[:space:]]*:' | sed 's/"\([a-z]*\)".*/script:\1/' | sort -u | tr '\n' ' '
  fi
  for file in compose.yaml compose.yml docker-compose.yaml docker-compose.yml; do
    if [ -f "$1/$file" ]; then printf 'compose '; break; fi
  done
  for file in "$1"/*.sln "$1"/*.slnx "$1"/*.csproj; do
    if [ -f "$file" ]; then printf 'dotnet '; break; fi
  done
  if [ -f "$1/go.mod" ]; then printf 'go '; fi
  if [ -f "$1/Cargo.toml" ]; then printf 'cargo '; fi
  if [ -f "$1/Makefile" ]; then printf 'make '; fi
  if [ -f "$1/package.json" ]; then printf 'node '; fi
  if [ -f "$1/pyproject.toml" ] || [ -f "$1/requirements.txt" ]; then printf 'python '; fi
  if [ -f "$1/pom.xml" ] || [ -f "$1/build.gradle" ] || [ -f "$1/build.gradle.kts" ]; then printf 'java '; fi
  if [ -f "$1/composer.json" ]; then printf 'php '; fi
  if [ -f "$1/Gemfile" ]; then printf 'ruby '; fi
  for file in "$1"/*.tf; do
    if [ -f "$file" ]; then printf 'terraform '; break; fi
  done
}

last_use() {
  stat -c %Y "$1/.git/index" "$1/.git/logs/HEAD" "$1/.git/HEAD" 2>/dev/null | sort -rn | head -n 1
}

{
  find . -mindepth 1 -maxdepth 1 -type d ! -name '.*'
  find . -mindepth 2 -maxdepth 5 \( -name node_modules -o -name '.worktrees' -o -name '.wt-*' -o -name _wt -o -name '.terraform*' -o -name '.build' \) -prune \
    -o -type d -name .git -print -prune | sed 's#/\.git$##'
} | sort -u | while IFS= read -r path; do
  branch=
  if [ -f "$path/.git/HEAD" ]; then
    read -r head < "$path/.git/HEAD"
    case $head in
      "ref: refs/heads/"*) branch=${head#ref: refs/heads/} ;;
      *) branch=$(printf %.7s "$head") ;;
    esac
  fi
  printf '%s\t%s\t%s\t%s\n' "${path#./}" "$branch" "$(hints "$path")" "$(last_use "$path")"
done
