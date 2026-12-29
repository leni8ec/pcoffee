# Analogous tools: source-verified comparison

## Scope researched

Need: one convenient way to control Windows 11 sleep locally (tray icon) and remotely from a MacBook over SSH with clean CLI commands (no `taskkill`, no `schtasks`), plus remote power-on/off over the network. Also checked whether an OpenCode Run extension already solves it.

## Confirmed findings

### PowerToys Awake (Microsoft)

- **Source**: [official docs](https://learn.microsoft.com/en-us/windows/powertoys/awake) (updated 2026-11-17, checked 2026-12-29), [module README](https://github.com/microsoft/PowerToys/tree/main/src/modules/awake).
- **Behavior**: `PowerToys.Awake.exe --use-pt-config` watches `%LOCALAPPDATA%\Microsoft\PowerToys\Awake\settings.json` and updates the tray state when the file changes. `awake_mode`: `0` passive, `1` indefinite, `2` timed, `3` expirable; timed uses `awake_hours` and `awake_minutes`. CLI flags include `--display-on`, `--time-limit`, `--expire-at`, `--pid` and `--use-parent-pid`. `--pid` attaches Awake to one existing process and terminates Awake when that process exits; there is no command launcher, named multi-lease registry, TTL refresh API, watched-app list, sleep timer, or sleep-timer deferral.
- **Important discrepancy**: the installed 0.103 `settings.json` uses `awake_mode` / `awake_hours` / `awake_minutes` / `awake_keep_display_on`, while the docs example shows `mode` / `intervalHours` / `intervalMinutes`. Read the live file before writing.
- **Conflict guard**: if Awake is enabled in the main PowerToys settings (`"Awake": true`), the main app may overwrite the file; keep it `false` when driving the standalone executable.
- **Pros**: mature, official, tray icon, can switch a running process without `taskkill`, process-bound mode for a single agent.
- **Cons**: full PowerToys install is heavy; no one-click on/off tray toggle (mode selection required); no remote wake; editing JSON is awkward as a daily CLI.

### CHerSun/NoSleep

- **Source**: [README](https://github.com/CHerSun/NoSleep), [Program.cs](https://github.com/CHerSun/NoSleep/blob/main/Sources/NoSleep/Program.cs), [README.ru.md](https://github.com/CHerSun/NoSleep/blob/main/README.ru.md). Last push 2026-10-28, 294 stars, Unlicense. README re-checked 2026-12-29.
- **Behavior**: left-click tray icon toggles on/off; Russian/English/Chinese UI; "Configure apps to monitor" watched-app list (any listed app running keeps NoSleep enabled, none running disables it; only while the user enabled NoSleep); Keep screen on; remembers state; handles Modern Standby (S0) with optional activity simulation. No sleep timer, wake timer, wake-on-LAN, named lease API/TTL, command wrapper, or IPC; the only CLI flag is `--lang`.
- **Critical limitation for remote control**: `Program.cs` accepts only `--lang`; it uses a `Mutex` plus a `MessageBox` for a second instance, has no IPC and no config-file watcher, and reads `EnabledState` once at startup.
- **Pros**: the most convenient tray UX of all candidates, lightweight (~180 KB), no admin rights, actively maintained.
- **Cons**: cannot be toggled from CLI over SSH without killing and relaunching the process; no remote wake.

### StewardFurnace/Caffeine-for-Windows

- **Source**: [README](https://github.com/StewardFurnace/Caffeine-for-Windows/blob/main/README.md), [Program.cs](https://github.com/StewardFurnace/Caffeine-for-Windows/blob/main/src/Program.cs). Created 2026-09-28, 14 stars, MIT, portable single `.exe`. README re-checked 2026-12-29.
- **Behavior**: `-on`, `-off`, `-minutes N`; `SetThreadExecutionState`; presets for 15/30 min, 1/2/4/8 h or indefinite; timer and display options (`Keep display on`). README documents no watched apps, process/PID binding, command wrapper, sleep timer, wake timer, or IPC.
- **Critical limitation**: `Program.cs` uses `Local\CaffeineForWindows.SingleInstance` mutex with no IPC; a repeated launch shows a MessageBox ("already running"). Flags set startup state only.
- **Pros**: fresh Win11-compatible remake, portable, simple tray click, clean API use.
- **Cons**: cannot control an already running instance from SSH; MessageBox is unusable in a headless session; no remote wake.

### gershnik/keep-awake

- **Source**: [README](https://github.com/gershnik/keep-awake). Last push 2026-05-18, 4 stars, BSD-3-Clause. README re-checked 2026-12-29.
- **Behavior**: starts a lightweight background copy that holds sleep until terminated; `list` and `stop <pid>`; timeout syntax in seconds or `Nd Nh Nm Ns`; does not change global power settings. Useful over SSH because the Windows SSH server terminates child processes when the session ends. No named multi-lease API/TTL refresh, watched-app list, command launcher, tray, sleep timer, or sleep-timer deferral.
- **Pros**: purpose-built for SSH sessions, clean CLI, no orphaned settings after abnormal termination.
- **Cons**: no tray icon or visual status; stopping requires a PID from `list`.

### Zhorn Caffeine

- **Source**: [official Zhorn Software page](https://www.zhornsoftware.co.uk/caffeine/) (fetched 2026-12-29).
- **Confirmed behavior**: tray icon double-click toggles active/inactive; default action simulates F15 every 59 seconds (configurable interval); `-stes` requests Windows stay-awake via `SetThreadExecutionState` instead of simulated input; `-allowss` prevents sleep but allows the screensaver. Controls a running instance with `-appon`, `-appoff`, `-apptoggle`, `-appexit`, `-replace`; timers `-activefor:xx`, `-inactivefor:xx`, `-exitafter:xx`, `-activeperiods:xxxx-yyyy`; `-onac`; `-watchwindow:xx` makes it active only while a window with that title substring exists; `-cpu:xx`; `-notify`; `-notwhenlocked`. No process/PID binding, sleep timer, wake timer, Wake-on-LAN, or command wrapper on the official page; closed source.
- **Pros**: long-lived, small single tray executable; does control an already-running instance from CLI.
- **Cons**: relies on synthetic input unless `-stes`; window-title watching rather than executable path; no sleep/wake scheduling or WoL.

### OpenCode plugins and desktop support

- [AuroraAeon/opencode-stay-awake](https://github.com/AuroraAeon/opencode-stay-awake): OpenCode v2 plugin using `caffeinate -dims -w <pid>` on macOS and `systemd-inhibit` on Linux; **inert no-op on Windows**.
- [Wintego/opencode-nosleep](https://github.com/Wintego/opencode-nosleep): Windows plugin that prevents sleep while an OpenCode session is active, Modern Standby aware; no tray icon and no manual switch.
- OpenCode v2 desktop feature requests [№58858](https://github.com/anomalyco/opencode/issues/58858) and [№63082](https://github.com/anomalyco/opencode/issues/63082) propose a built-in "keep awake while agents work" setting; both were open at verification time.
- **Pros**: automatic hold scoped to agent activity.
- **Cons**: no ready-made extension for the full requirement (tray + remote CLI + wake) on Windows.

### Other utilities noted

- [cesarferreira/keepawake](https://github.com/cesarferreira/keepawake): Rust, tray + CLI on macOS/Windows/Linux, pause/resume from the tray menu, daily windows; no IPC to control an existing instance from SSH.
- [ktsu.NoSleep](https://www.nuget.org/packages/ktsu.nosleep): cross-platform .NET tool with `--status` / `--off` flags at launch, no cross-process tray control confirmed.

## Unverified

- [Tailscale Wake-on-LAN](https://tailscale.com/blog/wake-on-lan): the August 2025 post states Tailscale cannot send WoL magic packets into a local network because it operates a layer above them; the 2026 changelog mentions WoL for peer node wake-ups, but its applicability to this scenario was not tested.

## Summary (verified 2026-12-29)

| Tool | Tray | CLI control of running instance | Remote wake | License | Confirmed |
|---|---|---|---|---|---|
| PowerToys Awake | ✓ | ✓ via `settings.json` / CLI flags | — | MIT | ✓ |
| CHerSun/NoSleep | ✓ | — | — | Unlicense | ✓ |
| StewardFurnace Caffeine | ✓ | — | — | MIT | ✓ |
| gershnik/keep-awake | — | ✓ via PID (`list`/`stop`) | — | BSD-3-Clause | ✓ |
| Zhorn Caffeine | ✓ | ✓ (`-appon`/`-appoff`/`-apptoggle`) | — | proprietary | ✓ |
| OpenCode plugins | — | — | — | varies | ✓ |

| Tool | Named leases (id/TTL) | Watched apps | PID / command wrapper | Sleep timer deferral |
|---|---|---|---|---|
| pcoffee | ✓ JSON/CLI, multiple IDs, refresh/expiry | ✓ full exe path, checked once a minute, Clear all | ✓ `pc lease run -- <command>` | ✓ countdown/soon after last lease |
| PowerToys Awake | partial: single PID-bound hold (`--pid` / `--use-parent-pid`) | — | partial: attaches to existing PID, no command launcher | — (no sleep timer) |
| Zhorn Caffeine | — | partial: `-watchwindow:xx` window-title match | — | — (no sleep timer) |
| Caffeine-for-Windows | — | — | — | — (no sleep timer) |
| CHerSun/NoSleep | partial: watched app list as one automatic hold | ✓ app list (only while enabled) | — | — (no sleep timer) |
| gershnik/keep-awake | partial: background hold with timeout and own PID list/stop | — | partial: session-bound background hold, no command launcher | — (no sleep timer) |
| OpenCode plugins | partial: session-scoped hold for OpenCode only | — | — | — (no sleep timer) |
