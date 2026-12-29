# setsid: without it, an interactive bash stops itself when it is not in the foreground of a terminal.
# fish prints "alias name 'command'", with everything escaped twice, and the others "name='command'" or "alias name='command'".
timeout -k 2 15 setsid "$S" "$FLAGS" 'echo @@; alias' 2>/dev/null </dev/null | sed '/^@@$/,$!d' | sed 1d | case ${S##*/} in
  fish) sed -n '/^alias /{ s/\\\(.\)/\1/g; s/^alias \([^ =]*\) '\''/\1=$'\''/; s/^alias \([^ =]*\) /\1=/; p; }' ;;
  *) sed 's/^alias //' ;;
esac
true
