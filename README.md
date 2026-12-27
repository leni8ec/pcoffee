[English](README.md) | [Русский](README.ru.md)

# pcoffee

[![Tests](https://github.com/leni8ec/pcoffee/actions/workflows/tests.yml/badge.svg)](https://github.com/leni8ec/pcoffee/actions/workflows/tests.yml)

![pcoffee](assets/preview.png)

**Keeps device awake while your AI agents work. Drink coffee! ☕**

A small free, open-source **keep awake** tray utility for Windows 10/11 and a lightweight **Caffeine alternative**: prevent Windows from sleeping while AI agents run, set sleep and wake timers, control everything over SSH, and wake the PC over the network with Wake-on-LAN. No background service, no `taskkill`.

## Why pcoffee

A lightweight **Caffeine alternative** and **PowerToys Awake alternative** for Windows: a clickable tray icon, CLI control of the running process over SSH, sleep/wake timers, and Wake-on-LAN in one portable utility without a background service.

| Tool | Tray one-click | CLI control of running instance | SSH | Hold timer | Sleep timer | Wake timer | Wake-on-LAN | Display on | Portable / admin | License |
|---|---|---|---|---|---|---|---|---|---|---|
| **pcoffee** | yes | yes — `pc hold/sleep/awake/release/display/theme/lang/wake/st` | yes | yes | yes | yes (admin) | yes | yes | portable; admin only for `awake` | MIT |
| PowerToys Awake | partial (mode menu) | partial (`--use-pt-config` + JSON) | partial (edit JSON) | yes | — | — | — | yes (`awake_keep_display_on`) | needs PowerToys install | MIT |
| Caffeine (Zhorn) | yes | not confirmed (closed source) | not confirmed | yes | — | — | — | unverified | single tray exe | proprietary |
| Caffeine-for-Windows | yes | — (no IPC; startup flags `-on`, `-off`, `-minutes`) | — | yes (`-minutes`) | — | — | — | yes | portable single exe | MIT |
| NoSleep | yes | — (no IPC; `--lang` only) | — | yes (watched apps) | — | — | — | partial | portable, no admin | Unlicense |
| keep-awake | — | via PID (`list`, `stop <pid>`) | yes | yes (timeout) | — | — | — | — | portable CLI | BSD-3-Clause |
| OpenCode plugins | — | — | — | while agent session runs | — | — | — | — | depends on plugin | varies |

pcoffee's distinct combination: one-click tray toggle **and** full CLI/SSH control of the running process, plus sleep timer, wake timer, display hold and Wake-on-LAN in one small portable utility. Full source-checked comparison and links: [research/candidates.md](research/candidates.md).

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

![pcoffee time picker](assets/dialog.png)

- One compact dark popup for both relative duration and clock time: enter the concrete clock time or type `25` / `365` minutes in the field or anywhere in the dialog; separators `.`, `,`, `-`, `:` turn into `HH:mm`; duration is shown in hours, with slider, quick presets, and automatic remembering of the last relative duration.

**CLI and network**
- CLI controls the running tray directly, without restarting it or killing processes.
- Short time syntax: `60` means "in 60 minutes"; `.`, `,`, `-`, or `:` means a clock time (`22.50`, `22,50`, `22-50`, `22:50`).
- Multiline status via `pc st`.
- Wake-on-LAN by MAC or local IP on the same network.

## Quick start

Windows 10/11, no extra dependencies to install. Download the latest release from [GitHub Releases](https://github.com/leni8ec/pcoffee/releases/latest) and unpack `pcoffee.zip`:

- `pcoffee.exe` — double-click to start the tray without a console window.
- `pc.exe` — console CLI; run `pc help` for quick help or `pc st` for status. Add the unpacked folder to your `PATH` to call `pc` from any terminal.

## Installation

### Scoop

The repository is also a Scoop bucket (`bucket/pcoffee.json`), so a custom bucket install is:

```powershell
scoop bucket add pcoffee https://github.com/leni8ec/pcoffee
scoop install pcoffee
```

This installs both `pcoffee.exe` (tray) and `pc.exe` (CLI) from the GitHub release archive. To submit the manifest to Scoop Extras after a release, copy `bucket/pcoffee.json` into the Extras `bucket/` directory through a PR.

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
| `pc purge` | stop tray, remove wake timer and delete pcoffee settings |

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

## Building from source

For contributors or manual builds on Windows 10/11 with the built-in .NET Framework compiler (no SDK needed):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1
.\bin\pc.exe install
.\bin\pc.exe hold 90
.\bin\pc.exe st
```

`scripts\build.ps1` creates `bin\pcoffee.exe` and `bin\pc.exe`; `.\bin\pc.exe install` adds `bin` to your user `PATH` and starts the tray. Tests, packaging and release builds are described in [docs/build.md](docs/build.md).

## Cleanup

Run `pc purge` to stop the tray, remove an armed wake timer and delete `%LOCALAPPDATA%\pcoffee` in one step. Run it from an elevated terminal if a wake timer was armed, because deleting the scheduled task requires administrator rights. To remove the binaries too, run `scoop uninstall pcoffee` for a Scoop install or delete the unpacked folder.

## License

MIT ([LICENSE](LICENSE)). Code and the color icon are original; the mono cup uses Lucide `coffee` under ISC (`assets/LUCIDE-LICENSE.txt`).

Documentation map: [INDEX.md](INDEX.md). Project rules: [AGENTS.md](AGENTS.md). Plans: [PLANS.md](PLANS.md).
