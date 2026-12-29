case $TOPIC in
  Clock) hwclock -s ;;
  Interop) echo ':WSLInterop:M::MZ::/init:PF' > /proc/sys/fs/binfmt_misc/register ;;
  Docker) systemctl start docker 2>/dev/null || service docker start ;;
  FileWatchers)
    watches=524288
    mkdir -p /etc/sysctl.d
    echo "fs.inotify.max_user_watches=$watches" > /etc/sysctl.d/60-distrodeck.conf
    echo $watches > /proc/sys/fs/inotify/max_user_watches
    ;;
  *) exit 1 ;;
esac
