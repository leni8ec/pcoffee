[English](README.md) | [Русский](README.ru.md)

# pcoffee

[![Tests](https://github.com/leni8ec/pcoffee/actions/workflows/tests.yml/badge.svg)](https://github.com/leni8ec/pcoffee/actions/workflows/tests.yml)

![pcoffee](assets/preview.png)

**Keeps device awake while your AI agents work. Drink coffee! ☕**

A small free, open-source **keep awake** tray utility for Windows 10/11 and a lightweight **Caffeine alternative**: prevent Windows from sleeping while AI agents run, set sleep and wake timers, control everything over SSH, and wake the PC over the network with Wake-on-LAN. No background service, no `taskkill`.

## Why pcoffee

A lightweight **Caffeine alternative** and **PowerToys Awake alternative** for Windows: a clickable tray icon, CLI control of the running process over SSH, sleep/wake timers, and Wake-on-LAN in one portable utility without a background service.

| Feature | **pcoffee** | PowerToys Awake | Caffeine (Zhorn) | Caffeine-for-Windows | NoSleep | keep-awake | OpenCode plugins |
|---|---|---|---|---|---|---|---|
| Tray one-click | yes | partial (mode menu) | yes | yes | yes | — | — |
| CLI control of running instance | yes | partial (`--use-pt-config` + JSON; `--pid` / `--time-limit`) | yes (`-appon`, `-appoff`, `-apptoggle`) | — (startup flags `-on`, `-off`, `-minutes`) | — (`--lang` only) | via PID (`list`, `stop <pid>`) | — |
| SSH | yes | partial (edit JSON) | partial (CLI switches; SSH untested) | — | — | yes | — |
| Hold timer | yes | yes (`--time-limit`, `--expire-at`) | yes (`-activefor`, `-exitafter`, `-activeperiods`) | yes (`-minutes`) | yes (watched apps) | yes (timeout) | while agent session runs |
| Sleep timer | yes | — | — | — | — | — | — |
| Wake timer | yes (admin) | — | — | — | — | — | — |
| Wake-on-LAN | yes | — | — | — | — | — | — |
| Display hold | yes | yes (`--display-on` / Keep screen on) | partial (`-stes` / simulated input) | yes | yes (Keep screen on) | — | — |
| Display off | yes | — | — | — | — | — | — |
| Portable / admin | portable; admin only for wake timer | needs PowerToys install | single tray exe | portable single exe | portable, no admin | portable CLI | depends on plugin |
| License | MIT | MIT | proprietary | MIT | Unlicense | BSD-3-Clause | varies |

**Per-program sleep holds and automation**

| Feature | **pcoffee** | PowerToys Awake | Caffeine (Zhorn) | Caffeine-for-Windows | NoSleep | keep-awake | OpenCode plugins |
|---|---|---|---|---|---|---|---|
| Named leases (id / TTL) | yes (JSON + CLI, refresh/expiry, multiple IDs) | partial (single PID-bound hold via `--pid` / `--use-parent-pid`; no named IDs or TTL refresh) | no (single global toggle) | no | partial (watched app list acts as one automatic hold; no API/TTL/named release) | partial (background hold with timeout and PID `list`/`stop`; no named API/TTL refresh) | partial (session-scoped hold for OpenCode only) |
| Watched apps | yes (full exe path, running-process picker, checked once a minute) | no | partial (`-watchwindow:xx` matches window title, not exe path) | no | yes (app list; works only while NoSleep is enabled) | no | no |
| PID / command wrapper | yes (`pc lease run -- <command>`) | partial (`--pid` attaches to an existing process; no command launcher) | no | no | no | partial (background copy tied to the launching session; no command launcher) | no |
| Sleep timer deferred by work | yes (`prolong` by the Windows sleep timeout, or `soon` after last lease) | no (no sleep timer) | no (no sleep timer) | no (no sleep timer) | no (no sleep timer) | no (no sleep timer) | no (no sleep timer) |

pcoffee's distinct combination: one-click tray toggle **and** full CLI/SSH control of the running process, plus sleep timer, wake timer, display hold, Wake-on-LAN, named per-program sleep leases with TTL, watched programs, a command wrapper and sleep-timer deferral in one small portable utility. Full source-checked comparison and links: [docs/research/candidates.md](docs/research/candidates.md) (verified 2026-12-29).

## Features

**Tray**
- Left-click the coffee icon to toggle ON / OFF; right-click opens the menu, and the tooltip shows the current state.
- Two icon themes (`color` and `mono`) and one indicator dot per active timer; an active program lease adds a lock badge and prevents the tray toggle from turning sleep off (only explicit `pc release` or the lease owner clears it).
- Optional autostart at Windows sign-in from the top-level `Autostart` menu item or `pc tray autostart add`.
- `About (v<version>) ...` menu item opens the repository homepage.
- `Leases` submenu for per-program sleep holds and watched programs, with a running-process picker, live running/not-running state (checked once a minute) and `Clear all`.
- English and Russian interface, switchable in the menu or CLI.

**Three timers**
- **Hold** keeps Windows awake indefinitely, for a duration, or until a clock time.
- **Sleep** suspends the PC later or immediately.
- **Awake** wakes the PC from sleep at a chosen time using a Windows wake timer. Needs administrator rights and works from sleep/hibernate (S3/S4), not from full shutdown.
- Up to three timers can run at once; conflicting ones are cancelled automatically so they never overlap.

**Easy time entry**

![pcoffee time picker](assets/dialog.png)

- One compact dark popup for both relative duration and clock time: enter a clock time or type `25` / `365` minutes in the field or anywhere in the dialog; separators `.`, `,`, `-`, `:` turn into `HH:mm`; duration is shown in hours, with slider, quick presets, and automatic remembering of the last relative duration.

**CLI and network**
- CLI controls the running tray directly, without restarting it or killing processes.
- Short time syntax: `60` means "in 60 minutes"; `.`, `,`, `-`, or `:` means a clock time (`22.50`, `22,50`, `22-50`, `22:50`).
- Current status and active timers via `pc status`.
- Per-program sleep-hold leases (`pc lease hold <id> [ttl]`, `pc lease release <id>`, `pc lease status`), a command wrapper (`pc lease run`), and sleep-after-work mode (`pc lease mode prolong|soon`: prolong by the Windows system sleep timeout with the actual duration shown in the menu, or sleep in 5 seconds); adapters can also send `{"v":1,...}` JSON lines over the local control pipe.
- Wake-on-LAN (magic packet) by MAC or local IP on the same network.
- Turn off the display (`pc display off`); power actions (sleep now, hibernate, shut down, restart) are available from the tray menu and CLI.

## Quick start

Download [pcoffee.zip](https://github.com/leni8ec/pcoffee/releases/latest/download/pcoffee.zip), extract it, and run `pcoffee.exe` (`pc.exe` for the CLI).

## Installation

### Direct download

1. Download [pcoffee.zip](https://github.com/leni8ec/pcoffee/releases/latest/download/pcoffee.zip).
2. Extract it and run `pcoffee.exe` — the tray starts.
3. For the CLI, open a terminal in the extracted folder and run `.\pc.exe help` or `.\pc.exe tray start`; add the folder to `PATH` to use `pc` from anywhere.

### Scoop

The repository is also a Scoop bucket (`bucket/pcoffee.json`), so a custom bucket install is:

```powershell
scoop bucket add pcoffee https://github.com/leni8ec/pcoffee
scoop install pcoffee
```

This installs both `pcoffee.exe` (tray) and `pc.exe` (CLI) from the GitHub release archive and exposes the CLI as both `pc` and `pcoffee`; the Start menu shortcut launches the tray.

## Commands

| Command | What it does |
|---|---|
| `pc tray start \| exit` | start tray / close tray |
| `pc tray autostart add \| remove` | enable / disable autostart at Windows sign-in |
| `pc status \| st` | show status and active timers |
| `pc hold` / `pc release` | keep awake / stop holding, cancel all timers and clear leases |
| `pc hold 90` / `pc hold until 22:50` | hold for 90 min / until 22:50 |
| `pc hold reset` | cancel the hold timer |
| `pc lease hold <id> [ttl]` | keep awake for a named lease (ttl in seconds; omit for no expiry) |
| `pc lease release <id>` | release one named lease |
| `pc lease status` | show active leases and hold state |
| `pc lease run [--id <id>] [--ttl <sec>] -- <command>` | run a command under a lease and release on exit |
| `pc lease mode prolong\|soon` | sleep timer after the last lease ends (`prolong` = by the Windows sleep timeout read from the system, `soon` = in 5 s) |
| `pc sleep 60` / `pc sleep 22.50` | sleep after 60 min / at 22:50 |
| `pc sleep now` | suspend immediately (`pc sleep` is an alias) |
| `pc sleep reset` | cancel the sleep timer |
| `pc awake 60` / `pc awake 22.50` | wake from sleep (requires admin) |
| `pc awake reset` | remove the wake timer |
| `pc display hold` / `pc display release` | keep display on / allow display sleep |
| `pc display off` | turn off the display now (move mouse or press a key to wake) |
| `pc theme color\|mono` | switch icon theme |
| `pc lang en\|ru` | switch language |
| `pc wake <MAC\|IP> [--dry-run]` | Wake-on-LAN (magic packet) |
| `pc sleep` / `pc hibernate` | suspend (S3) / hibernate |
| `pc shutdown` / `pc restart` | power off / restart |
| `pc purge` | stop tray, remove wake timer, autostart and pcoffee data |
| `pc -v` / `pc --version` | show version |
| `pc help` | show the full command list, or `pc help <command>` for one command |

## Remote over SSH

Enable Windows OpenSSH Server (`sshd`) on the PC and add your public key to `%USERPROFILE%\.ssh\authorized_keys`. Then any machine that can reach the PC, Mac, Linux, or another Windows box, can run the same commands:

```sh
ssh <user>@<pc-host> "pc hold 90"
ssh <user>@<pc-host> "pc status"
ssh <user>@<pc-host> "pc sleep 60"
ssh <user>@<pc-host> "pc release"
```

To wake the PC when it is asleep, run `python3 scripts/wake.py <MAC|IP>` on an always-on device in the same LAN (broadcast does not cross VPN/TUN). `scripts/pc.sh` is an optional wrapper; set `WIN_HOST`, `WIN_PC`, and `HUB_HOST` for your environment.

## Building from source

See [docs/build.md](docs/build.md) for build, test, packaging and release instructions.

## Cleanup

Run `pc purge` to stop the tray, remove an armed wake timer, remove autostart and delete `%LOCALAPPDATA%\pcoffee` in one step. Run it from an elevated terminal if a wake timer was armed, because deleting the scheduled task requires administrator rights. To remove the binaries too, run `scoop uninstall pcoffee` for a Scoop install or delete the unpacked folder.

## License

MIT ([LICENSE](LICENSE)). Code and the color icon are original; the mono cup uses Lucide `coffee` under ISC (`assets/LUCIDE-LICENSE.txt`).

Documentation map: [INDEX.md](INDEX.md). Project rules: [AGENTS.md](AGENTS.md). Plans: [PLANS.md](PLANS.md).
