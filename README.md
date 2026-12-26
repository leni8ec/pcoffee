# pcoffee

![pcoffee](assets/preview.png)

**Keeps device awake while your AI agents work. Drink coffee! ☕**

A small Windows 11 tray utility that keeps your PC awake while agents run, lets you control it over SSH, and can wake it over the network. No background service, no `taskkill`.

## Why pcoffee

No single ready-made tool gives you a clickable tray icon, remote CLI control of the running process, and remote wake in one place. PowerToys Awake has no one-click toggle, NoSleep cannot be switched from CLI, and keep-awake has no tray icon. pcoffee puts those pieces together without a heavy bundle. Full source-checked comparison: [research/candidates.md](research/candidates.md).

## Features

**Tray**
- Left-click the coffee icon to toggle ON / OFF; right-click opens the menu, and the tooltip shows the current state.
- Two icon themes (`color` and `mono`) and one indicator dot per active timer.
- English and Russian interface, switchable in the menu or CLI.

**Three timers**
- **Hold** keeps Windows awake indefinitely, for a duration, or until a clock time.
- **Sleep** suspends the PC later or immediately.
- **Awake** wakes the PC from sleep at a chosen time using a Windows wake timer. Needs administrator rights and works from sleep/hibernate (S3/S4), not from full shutdown.
- Up to three timers can run at once; conflicting ones are cancelled automatically so they never overlap.

**Easy time entry**
- One compact dark popup for both relative duration and clock time: set the concrete `At` time or type `25` / `365` minutes in the field or anywhere in the dialog; separators `.`, `,`, `-`, `:` turn into `HH:mm`; duration is shown in hours, with slider, quick presets, and automatic remembering of the last relative duration.

**CLI and network**
- CLI controls the running tray directly, without restarting it or killing processes.
- Short time syntax: `60` means "in 60 minutes"; `.`, `-`, or `:` means a clock time (`22.50`, `22-50`, `22:50`).
- Multiline status via `pc st`.
- Wake-on-LAN by MAC or local IP on the same network.

## Quick start

Windows 10/11, no extra dependencies to install.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1
.\bin\pc.exe install
.\bin\pc.exe hold 90
.\bin\pc.exe st
```

Double-clicking `bin\pcoffee.exe` starts the tray without a console window. `bin\pc.exe` is the console CLI built from the same source; `install` adds `bin` to your user `PATH`, so `pc hold 90` works in new terminals. Running `pc` with no arguments prints quick help.

## Commands

| Command | What it does |
|---|---|
| `pc st` | multiline status |
| `pc hold` / `pc release` | keep awake / release everything |
| `pc hold 90` / `pc hold until 22:50` | hold for 90 min / until 22:50 |
| `pc hold reset` | cancel the hold timer |
| `pc sleep 60` / `pc sleep 22.50` | sleep after 60 min / at 22:50 |
| `pc sleep now` / `pc sleep reset` | suspend immediately / cancel the sleep timer |
| `pc awake 60` / `pc awake 22.50` | wake from sleep (requires admin) |
| `pc awake reset` | remove the wake timer |
| `pc display on\|off` | keep display on |
| `pc theme color\|mono` | switch icon theme |
| `pc lang en\|ru` | switch language |
| `pc wake <MAC\|IP> [--dry-run]` | Wake-on-LAN magic packet |
| `pc hibernate` / `pc shutdown` / `pc restart` | power actions |

Aliases: `on` = `hold`, `off` / `reset` = `release`, `st` = `status`.

## Remote over SSH

Enable Windows OpenSSH Server (`sshd`) on the PC and add your public key to `%USERPROFILE%\.ssh\authorized_keys`. Then any machine that can reach the PC, Mac, Linux, or another Windows box, can run the same commands:

```sh
ssh <user>@<pc-host> "pc hold 90"
ssh <user>@<pc-host> "pc st"
ssh <user>@<pc-host> "pc sleep 60"
ssh <user>@<pc-host> "pc release"
```

To wake the PC when it is asleep, run `python3 scripts/wake.py <MAC|IP>` on an always-on device in the same LAN (broadcast does not cross VPN/TUN). `scripts/pc.sh` is an optional wrapper; set `WIN_HOST`, `WIN_PC`, and `HUB_HOST` for your environment.

## License

MIT ([LICENSE](LICENSE)). Code and the color icon are original; the mono cup uses Lucide `coffee` under ISC (`assets/LUCIDE-LICENSE.txt`).

Documentation map: [INDEX.md](INDEX.md). Project rules: [AGENTS.md](AGENTS.md).
