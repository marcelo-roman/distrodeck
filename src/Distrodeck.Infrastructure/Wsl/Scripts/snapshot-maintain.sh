restic forget --host "$DISTRIBUTION" --tag distrodeck --group-by host --keep-daily 7 --keep-weekly 4 --keep-monthly 6 --prune >/dev/null
check $?
restic check --read-data-subset=2% >/dev/null
case $? in 0) ;; 11) fail Locked ;; *) fail Damaged ;; esac
