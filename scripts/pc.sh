#!/bin/sh
# Mac wrapper for pcoffee: Windows sleep control and Wake-on-LAN.
# Configure via environment (or a local file you source), never hardcode host addresses here:
#   WIN_HOST=user@<pc-host>         SSH target on Windows
#   WIN_PC='C:\path\to\pcoffee.exe' path to pcoffee.exe on the Windows host
#   HUB_HOST=<always-on-lan-node>   SSH alias of a node on the same LAN
#   WAKE_PY=<path/to/wake.py>       defaults to wake.py next to this script

WIN_HOST="${WIN_HOST:?set WIN_HOST (e.g. user@pc-host)}"
WIN_PC="${WIN_PC:?set WIN_PC (Windows path to pcoffee.exe)}"
HUB_HOST="${HUB_HOST:?set HUB_HOST (always-on LAN node)}"
WAKE_PY="${WAKE_PY:-$(dirname "$0")/wake.py}"

cmd="$1"; shift

case "$cmd" in
  wake)
    target="$1"
    [ -n "$target" ] || { echo "usage: ./pc.sh wake <MAC|IP>" >&2; exit 1; }
    python3 "$WAKE_PY" "$target"
    ;;
  via-hub)
    target="$1"
    [ -n "$target" ] || { echo "usage: ./pc.sh via-hub <MAC|IP>" >&2; exit 1; }
    ssh "$HUB_HOST" "python3 ~/wake.py '$target'"
    ;;
  install|hold|on|off|release|reset|for|at|in|sleep|awake|hibernate|shutdown|restart|st|status|display|theme|lang|exit)
    ssh "$WIN_HOST" "\"$WIN_PC\" $cmd $*"
    ;;
  *)
    echo "commands: wake <MAC|IP> | via-hub <MAC|IP> | install|hold|on|off|release|reset|for N|at HH:mm|in N|sleep|awake|hibernate|shutdown|restart|st|status|display|theme|lang|exit" >&2
    exit 1
    ;;
esac
