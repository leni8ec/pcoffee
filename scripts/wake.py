#!/usr/bin/env python3
"""Send a Wake-on-LAN magic packet from macOS, Linux or Windows (stdlib only).

Accepts a MAC address or an IPv4 address on the same LAN (resolved via ARP).
Broadcast addresses are derived from local network interfaces, never hardcoded.

Usage:
  python3 wake.py <MAC>
  python3 wake.py <IP>
  python3 wake.py <MAC> --host <BROADCAST>
  python3 wake.py <IP> --dry-run
"""
import argparse
import ipaddress
import re
import socket
import subprocess
import sys

MAC_RE = re.compile(r"(?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}")


def resolve_mac(value: str) -> str:
    hexdigits = "".join(c for c in value if c.isalnum()).upper()
    if len(hexdigits) == 12 and all(c in "0123456789ABCDEF" for c in hexdigits):
        return hexdigits

    try:
        ip = ipaddress.IPv4Address(value)
    except ipaddress.AddressValueError:
        raise ValueError(f"bad MAC or IPv4: {value!r}")

    try:
        arp_args = ["arp", "-a" if sys.platform == "win32" else "-n", str(ip)]
        out = subprocess.run(
            arp_args, capture_output=True, text=True, timeout=3, check=False
        ).stdout
        pattern = re.compile(
            r"\(?\b" + re.escape(str(ip)) + r"\)?\s+(?:at\s+)?"
            r"((?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2})"
        )
        for line in out.splitlines():
            if "Interface:" in line or "Internet Address" in line:
                continue
            m = pattern.search(line)
            if m:
                return "".join(c for c in m.group(1).upper() if c in "0123456789ABCDEF")
    except (OSError, subprocess.SubprocessError):
        pass
    raise ValueError(f"no ARP entry for {ip}; use its MAC address instead")


def _broadcast_for(ip: str, mask: str) -> str | None:
    try:
        addr = int(ipaddress.IPv4Address(ip))
        m = int(ipaddress.IPv4Address(mask))
        if m == 0xFFFFFFFF:
            return None
        return str(ipaddress.IPv4Address(addr | (~m & 0xFFFFFFFF)))
    except ipaddress.AddressValueError:
        return None


def local_broadcasts() -> list[str]:
    """Derive subnet broadcasts from local interfaces; always include limited broadcast."""
    result = []
    try:
        if sys.platform.startswith("linux"):
            out = subprocess.run(["ip", "-4", "-o", "addr"], capture_output=True,
                                 text=True, timeout=2, check=False).stdout
            for cidr in re.findall(r"\binet\s+(\d+\.\d+\.\d+\.\d+/\d+)", out):
                ip, prefix = cidr.split("/")
                mask = str(ipaddress.IPv4Network(f"0.0.0.0/{prefix}", strict=False).netmask)
                b = _broadcast_for(ip, mask)
                if b:
                    result.append(b)
        elif sys.platform == "darwin":
            out = subprocess.run(["ifconfig"], capture_output=True,
                                 text=True, timeout=2, check=False).stdout
            for ip, mask in re.findall(r"\binet\s+(\d+\.\d+\.\d+\.\d+)\s+netmask\s+(0x[0-9a-fA-F]+)", out):
                b = _broadcast_for(ip, str(ipaddress.IPv4Address(int(mask, 16))))
                if b:
                    result.append(b)
        elif sys.platform == "win32":
            ps = ("Get-NetIPAddress -AddressFamily IPv4 | "
                  "Where-Object { $_.IPAddress -notlike '127.*' } | "
                  "ForEach-Object { \"$($_.IPAddress)/$($_.PrefixLength)\" }")
            out = subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", ps],
                                 capture_output=True, text=True, timeout=6, check=False).stdout
            for ip, prefix in re.findall(r"\b(\d+\.\d+\.\d+\.\d+)/(\d+)\b", out):
                mask = str(ipaddress.IPv4Network(f"0.0.0.0/{prefix}", strict=False).netmask)
                b = _broadcast_for(ip, mask)
                if b:
                    result.append(b)
            if not result:
                # Label-independent fallback for local ipconfig output.
                out = subprocess.run(["ipconfig"], capture_output=True,
                                     text=True, timeout=3, check=False).stdout
                lines = out.splitlines()
                for i, line in enumerate(lines):
                    m_ip = re.search(r"IPv4[^:]*:\s*(\d+\.\d+\.\d+\.\d+)", line)
                    if not m_ip or m_ip.group(1).startswith("127."):
                        continue
                    for nxt in lines[i + 1:i + 8]:
                        m_mask = re.search(r":\s*(\d+\.\d+\.\d+\.\d+)\s*$", nxt)
                        if not m_mask:
                            continue
                        candidate = m_mask.group(1)
                        mask_int = int(ipaddress.IPv4Address(candidate))
                        inv = (~mask_int) & 0xFFFFFFFF
                        if mask_int and (inv & (inv + 1)) == 0:
                            b = _broadcast_for(m_ip.group(1), candidate)
                            if b:
                                result.append(b)
                            break
    except (OSError, subprocess.SubprocessError):
        pass
    result.append("255.255.255.255")
    return list(dict.fromkeys(result))


def magic_packet(mac: str) -> bytes:
    return b"\xff" * 6 + bytes.fromhex(mac) * 16


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("target", help="MAC address or IPv4 address on the same LAN")
    parser.add_argument("--host", action="append", help="extra broadcast address")
    parser.add_argument("--dry-run", action="store_true", help="print packet, send nothing")
    args = parser.parse_args()

    mac = resolve_mac(args.target)
    packet = magic_packet(mac)
    targets = local_broadcasts() + (args.host or [])
    if args.dry_run:
        print(f"{mac} -> {len(packet)} bytes: {packet.hex()}")
        print(f"broadcasts: {', '.join(targets)}")
        print("dry-run: nothing sent")
        return 0

    sent = []
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
        for target in dict.fromkeys(targets):
            try:
                sock.sendto(packet, (target, 9))
                sent.append(target)
            except OSError as exc:
                print(f"skip {target}: {exc}", file=sys.stderr)
    print(f"magic packet sent for {args.target} ({mac}) to: {', '.join(sent)}")
    return 0 if sent else 1


if __name__ == "__main__":
    sys.exit(main())
