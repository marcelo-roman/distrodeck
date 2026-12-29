windows_drives=$(sed -n '/drvfs/s/^[^ ]* \([^ ]*\) .*/\1/p' "${MOUNTS:-/proc/mounts}" 2>/dev/null)

is_on_windows() {
  for drive in $windows_drives; do
    case $1/ in "$drive"/*) return 0 ;; esac
  done
  return 1
}
