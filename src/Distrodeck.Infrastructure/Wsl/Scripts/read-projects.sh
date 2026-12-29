cd "$ROOT" 2>/dev/null || exit 0
folder=$(mktemp -d) || exit 1
trap 'rm -rf "$folder"' EXIT
trap 'exit 1' HUP INT TERM PIPE # sh only cleans up on its own way out
renice -n 10 $$ >/dev/null 2>&1
tab=$(printf '\t')

{
  find . -mindepth 1 -maxdepth 1 -type d ! -name '.*'
  find . -mindepth 2 -maxdepth 5 \( -name node_modules -o -name '.worktrees' -o -name '.wt-*' -o -name _wt -o -name '.terraform*' -o -name '.build' \) -prune \
    -o -type d -name .git -print -prune | sed 's#/\.git$##'
} | sort -u > "$folder/projects"

while IFS= read -r path; do
  branch=
  if [ -f "$path/.git/HEAD" ]; then
    read -r head < "$path/.git/HEAD"
    case $head in
      "ref: refs/heads/"*) branch=${head#ref: refs/heads/} ;;
      *) branch=${head%"${head#???????}"} ;;
    esac
    printf '%s\n' "$path/.git/index" "$path/.git/logs/HEAD" "$path/.git/HEAD" >&4
  fi
  hints=
  for file in "$path"/*; do
    case ${file##*/} in
      package.json) hints="$hints node"; printf '%s\n' "$file" >&3 ;;
      pnpm-lock.yaml) hints="$hints runner:pnpm" ;;
      yarn.lock) hints="$hints runner:yarn" ;;
      bun.lock | bun.lockb) hints="$hints runner:bun" ;;
      compose.yaml | compose.yml | docker-compose.yaml | docker-compose.yml) hints="$hints compose" ;;
      *.sln | *.slnx | *.csproj) hints="$hints dotnet" ;;
      go.mod) hints="$hints go" ;;
      Cargo.toml) hints="$hints cargo" ;;
      Makefile) hints="$hints make" ;;
      pyproject.toml | requirements.txt | setup.py) hints="$hints python" ;;
      pom.xml | build.gradle | build.gradle.kts) hints="$hints java" ;;
      composer.json) hints="$hints php" ;;
      Gemfile) hints="$hints ruby" ;;
      pubspec.yaml) hints="$hints dart" ;;
      Package.swift) hints="$hints swift" ;;
      *.tf) hints="$hints terraform" ;;
    esac
  done
  printf '%s\t%s\t%s\n' "$path" "$branch" "$hints"
done < "$folder/projects" > "$folder/list" 3> "$folder/packages" 4> "$folder/git"

# One program for all the projects, instead of several for each one, takes a tenth of the time.
in_all() { tr '\n' '\000' | xargs -0 "$@" /dev/null 2>/dev/null; }

in_all stat -c "%Y$tab%n" < "$folder/git" > "$folder/uses"

in_all head -v -c 100000 < "$folder/packages" | awk '
  function finish(  count, names, i) {
    if (path == "" || !match(text, /"scripts"[ \t]*:[ \t]*[{][^}]*[}]/)) return
    text = substr(text, RSTART, RLENGTH)
    count = split("dev start build test lint", names, " ")
    printf "%s\t", path
    for (i = 1; i <= count; i++) if (text ~ ("\"" names[i] "\"[ \t]*:")) printf "script:%s ", names[i]
    print ""
  }
  /^==> .* <==$/ { finish(); text = ""; path = ($0 ~ /\/package\.json <==$/) ? substr($0, 5, length($0) - 21) : ""; next }
  { text = text " " $0 }
  END { finish() }' > "$folder/scripts"

# The files that Git follows tell the language even when nothing in the root of the project does. The first ones are enough.
grep '/index$' "$folder/git" | in_all head -v -c 200000 | tr '\000' '\n' |
  LC_ALL=C grep -aoE '^==> .*/\.git/index <==$|\.(tsx?|jsx?|mjs|cjs|vue|cs|fs|vb|go|py|rs|java|kts?|php|rb|dart|swift|c|cc|cpp|cxx|hpp|tf|sh|bash|ps1|html|css|scss)$' |
  LC_ALL=C awk '
  BEGIN {
    known = "ts typescript tsx typescript js javascript jsx javascript mjs javascript cjs javascript vue vue cs dotnet fs dotnet vb dotnet go go py python rs rust java java"
    known = known " kt kotlin kts kotlin php php rb ruby dart dart swift swift c c cc cpp cpp cpp cxx cpp hpp cpp tf terraform"
    count = split(known, pair, " "); for (i = 1; i < count; i += 2) language[pair[i]] = pair[i + 1]
    count = split("sh shell bash shell ps1 powershell html html css css scss css", pair, " "); for (i = 1; i < count; i += 2) support[pair[i]] = pair[i + 1]
  }
  function most(files,  name, best) { for (name in files) if (best == "" || files[name] > files[best]) best = name; return best }
  function finish(  name, total, i, first) {
    if (path == "") return
    for (name in files) total += files[name]
    printf "%s\t", path
    for (i = 0; i < 3 && (name = most(files)) != "" && files[name] * 5 >= total; i++) { printf "lang:%s ", name; delete files[name] }
    if (total == 0 && (name = most(others)) != "") printf "lang:%s ", name
    print ""
    for (name in files) delete files[name]
    for (name in others) delete others[name]
  }
  /^==> / { finish(); path = substr($0, 5, length($0) - 19); next }
  { extension = substr($0, 2) }
  extension in language { files[language[extension]]++; next }
  { others[support[extension]]++ }
  END { finish() }' > "$folder/languages"

awk -F "$tab" '
  FILENAME ~ /uses$/ { sub(/\/\.git\/.*$/, "", $2); if ($1 > used[$2] + 0) used[$2] = $1; next }
  FILENAME ~ /list$/ { sub(/^\.\//, "", $1); printf "%s\t%s\t%s%s%s\t%s\n", $1, $2, more["./" $1], languages["./" $1], $3, used["./" $1]; next }
  FILENAME ~ /scripts$/ { more[$1] = $2; next }
  { languages[$1] = $2 }' "$folder/uses" "$folder/scripts" "$folder/languages" "$folder/list"
