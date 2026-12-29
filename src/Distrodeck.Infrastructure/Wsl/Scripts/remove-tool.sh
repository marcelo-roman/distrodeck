TOOL_PATH=$(printf %s "$TOOL_PATH" | base64 -d)
real=$(readlink -f "$TOOL_PATH")
[ -e "$real" ] || fail "$SAY_NOT_FOUND" "$TOOL_PATH"
case $real in
  */.local/share/distrodeck/tools/"$TOOL"/* | /usr/local/share/distrodeck/tools/"$TOOL"/*)
    folder=${real%/"$TOOL"/*}/$TOOL
    find "$(dirname "$TOOL_PATH")" -maxdepth 1 -type l | while IFS= read -r link; do
      case $(readlink "$link") in "$folder"/*) run rm -f "$link" ;; esac
    done
    run rm -rf "$folder"
    ;;
  */.local/share/claude/versions/*) run rm -rf "${real%/versions/*}" "$TOOL_PATH" ;;
  */.dotnet/dotnet) run rm -rf "${real%/*}" "$TOOL_PATH" ;;
  */aws-cli/v2/*) run rm -rf "${real%/v2/*}" "$TOOL_PATH" "${TOOL_PATH}_completer" ;;
  */.local/bin/* | /usr/local/bin/*)
    run rm -f "$TOOL_PATH"
    case $TOOL in uv | bun) run rm -f "${TOOL_PATH}x" ;; esac
    ;;
  /usr/bin/* | /bin/* | /usr/sbin/* | /sbin/* | /usr/lib/* | /usr/lib64/* | /usr/share/* | /usr/libexec/*)
    # /bin and /usr/bin may be the same folder, and the database knows only one of the names.
    for path in "$real" "${real#/usr}" "/usr$real"; do
      case $MANAGER in
        apt) package=$(dpkg -S "$path" 2>/dev/null | head -n 1 | cut -d : -f 1) ;;
        dnf | zypper) package=$(rpm -qf --qf '%{NAME}\n' "$path" 2>/dev/null) || package= ;;
        pacman) package=$(pacman -Qqo "$path" 2>/dev/null) ;;
        apk) package=$(apk info -qW "$path" 2>/dev/null) ;;
      esac
      [ -z "$package" ] || break
    done
    [ -n "$package" ] || fail "$SAY_NO_PACKAGE" "$real"
    case $MANAGER in
      apt) run apt-get remove "$package" ;;
      dnf) run dnf remove "$package" ;;
      pacman) run pacman -Rs "$package" ;;
      zypper) run zypper remove "$package" ;;
      apk) run apk del -i "$package" ;;
    esac || exit 1
    ;;
  *) fail "$SAY_OTHER_PROGRAM" "$real" ;;
esac
done_with "$TOOL"
