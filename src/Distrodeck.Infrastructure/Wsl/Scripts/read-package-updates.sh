refresh_packages >/dev/null 2>&1 </dev/null || exit 1
case $MANAGER in
  apt) apt-get -s dist-upgrade 2>/dev/null | sed -n 's/^Inst \([^ ]*\) \[\([^]]*\)\] (\([^ ]*\).*/\1\t\2\t\3/p' ;;
  dnf)
    dnf -q check-update 2>/dev/null </dev/null | awk '/^Obsoleting/ { exit } NF == 3 { print $1, $2 }' | while read -r name version; do
      printf '%s\t%s\t%s\n' "${name%.*}" "$(rpm -q --qf '%{VERSION}-%{RELEASE}\n' "$name" 2>/dev/null | tail -n 1)" "$version"
    done
    ;;
  pacman) pacman -Qu 2>/dev/null | awk '$3 == "->" { print $1 "\t" $2 "\t" $4 }' ;;
  zypper) zypper --non-interactive -q list-updates 2>/dev/null </dev/null | sed -n 's/^v[^|]*|[^|]*| *\([^ |]*\) *| *\([^ |]*\) *| *\([^ |]*\).*/\1\t\2\t\3/p' ;;
  apk)
    apk version -l '<' 2>/dev/null | awk '$2 == "<" { print $1, $3 }' | while read -r package version; do
      name=${package%-*-r*}
      printf '%s\t%s\t%s\n' "$name" "${package#"$name"-}" "$version"
    done
    ;;
esac
true
