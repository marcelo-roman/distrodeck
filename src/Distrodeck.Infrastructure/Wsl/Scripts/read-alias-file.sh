case ${S##*/} in
  fish) cat "$ALIASES" 2>/dev/null | from_fish ;;
  *) cat "$ALIASES" 2>/dev/null || true ;;
esac
