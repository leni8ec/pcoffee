# Wake-on-LAN and SSH constraints (public facts)

General Windows 11 / macOS facts verified during the build. Host-specific IPs, MAC addresses, keys, and VPN configuration are in `docs/research/internal/` (gitignored).

## Sleep states

- `powercfg /availablesleepstates` reports whether the machine uses classic S3 or Modern Standby (S0), and whether Hibernate is available. Both work without elevation.
- Classic Wake-on-LAN from S3 works when the wired NIC is armed for magic packets. Modern Standby (S0) handles network wake differently and may not accept a legacy magic packet from sleep.
- `powercfg /devicequery wake_armed` works without elevation. Match its lines against `Get-NetAdapter.InterfaceDescription` (driver name), not `Name` (e.g. `Ethernet`), because the friendly interface name is often absent.
- `powercfg /requests` requires elevation; detect the Administrators role before calling it, otherwise PowerShell turns native stderr into an error.

## Wake-on-LAN

- Magic packet: `6 × 0xFF + 16 × MAC` = 102 bytes, sent over UDP port 9 to the subnet broadcast address. Because the sleeping NIC listens at the link layer (no IP stack, DHCP lease may change), the payload must contain the MAC. An IPv4 input is resolved to MAC from the local ARP table (`arp -n <ip>`); this works only on the same subnet while the ARP entry exists, otherwise pass the MAC directly.
- A sleeping PC cannot wake itself. The packet must come from another always-on device on the same physical subnet.
- Broadcast is not routed across VPN/TUN interfaces or over the internet; do not try to send WoL over them. For remote wake from outside the LAN, reach an always-on LAN node over VPN/SSH and have that node transmit the broadcast.

## SSH

- Windows 11 includes an optional OpenSSH Server (`sshd`); once running, it accepts `powershell -NoProfile -File <path> <command>` from a Mac.
- Authorize the Mac public key in the Windows user's `~/.ssh/authorized_keys`.
- Local host measurements and concrete command values are recorded in `docs/research/internal/remote-host.md` (gitignored).
