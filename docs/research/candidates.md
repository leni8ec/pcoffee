# Analogous tools: source-verified comparison

## Scope researched

Need: one convenient way to control Windows 11 sleep locally (tray icon) and remotely from a MacBook over SSH with clean CLI commands (no `taskkill`, no `schtasks`), plus remote power-on/off over the network. Also checked whether an OpenCode Run extension already solves it.

## Confirmed findings

### PowerToys Awake (Microsoft)

- **Source**: [official docs](https://learn.microsoft.com/en-us/windows/powertoys/awake), [module README](https://github.com/microsoft/PowerToys/tree/main/src/modules/awake).
- **Behavior**: `PowerToys.Awake.exe --use-pt-config` watches `%LOCALAPPDATA%\Microsoft\PowerToys\Awake\settings.json` and updates the tray state when the file changes. `awake_mode`: `0` passive, `1` indefinite, `2` timed, `3` expirable; timed uses `awake_hours` and `awake_minutes`. Also supports `--pid` and `--use-parent-pid`.
- **Important discrepancy**: the installed 0.103 `settings.json` uses `awake_mode` / `awake_hours` / `awake_minutes` / `awake_keep_display_on`, while the docs example shows `mode` / `intervalHours` / `intervalMinutes`. Read the live file before writing.
- **Conflict guard**: if Awake is enabled in the main PowerToys settings (`"Awake": true`), the main app may overwrite the file; keep it `false` when driving the standalone executable.
- **Pros**: mature, official, tray icon, can switch a running process without `taskkill`, process-bound mode for a single agent.
- **Cons**: full PowerToys install is heavy; no one-click on/off tray toggle (mode selection required); no remote wake; editing JSON is awkward as a daily CLI.

### CHerSun/NoSleep

- **Source**: [README](https://github.com/CHerSun/NoSleep), [Program.cs](https://github.com/CHerSun/NoSleep/blob/main/Sources/NoSleep/Program.cs), [README.ru.md](https://github.com/CHerSun/NoSleep/blob/main/README.ru.md). Last push 2026-10-28, 294 stars, Unlicense.
- **Behavior**: left-click tray icon toggles on/off; Russian/English/Chinese UI; watched-app automation; remembers state; handles Modern Standby (S0) with optional activity simulation.
- **Critical limitation for remote control**: `Program.cs` accepts only `--lang`; it uses a `Mutex` plus a `MessageBox` for a second instance, has no IPC and no config-file watcher, and reads `EnabledState` once at startup.
- **Pros**: the most convenient tray UX of all candidates, lightweight (~180 KB), no admin rights, actively maintained.
- **Cons**: cannot be toggled from CLI over SSH without killing and relaunching the process; no remote wake.

### StewardFurnace/Caffeine-for-Windows

- **Source**: [README](https://github.com/StewardFurnace/Caffeine-for-Windows/blob/main/README.md), [Program.cs](https://github.com/StewardFurnace/Caffeine-for-Windows/blob/main/src/Program.cs). Created 2026-09-28, 14 stars, MIT, portable single `.exe`.
- **Behavior**: `-on`, `-off`, `-minutes N`; `SetThreadExecutionState`; timer and display options.
- **Critical limitation**: `Program.cs` uses `Local\CaffeineForWindows.SingleInstance` mutex with no IPC; a repeated launch shows a MessageBox ("already running"). Flags set startup state only.
- **Pros**: fresh Win11-compatible remake, portable, simple tray click, clean API use.
- **Cons**: cannot control an already running instance from SSH; MessageBox is unusable in a headless session; no remote wake.

### gershnik/keep-awake

- **Source**: [README](https://github.com/gershnik/keep-awake). Last push 2026-05-18, 4 stars, BSD-3-Clause.
- **Behavior**: starts a lightweight background copy that holds sleep until terminated; `list` and `stop <pid>`; timeout syntax in seconds or `Nd Nh Nm Ns`; does not change global power settings.
- **Pros**: purpose-built for SSH sessions, clean CLI, no orphaned settings after abnormal termination.
- **Cons**: no tray icon or visual status; stopping requires a PID from `list`.

### Zhorn Caffeine

- **Source**: third-party download pages only; official command list not fetched.
- **Claimed behavior** (from the user's initial context): one tray process with `-appon` / `-appoff` / `-time` flags. Third-party pages mention `-activefor:`, `-on:`, `-off:`, and F15 key simulation every 59 seconds.
- **Pros**: matches the desired mechanism conceptually if the flags are accurate.
- **Cons**: old, closed-source, exact flag names **unverified**; relies on synthetic input.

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

- Exact Zhorn Caffeine flags (`-appon` / `-appoff` / `-time`) were not confirmed on an official site.
- [Tailscale Wake-on-LAN](https://tailscale.com/blog/wake-on-lan): the August 2025 post states Tailscale cannot send WoL magic packets into a local network because it operates a layer above them; the 2026 changelog mentions WoL for peer node wake-ups, but its applicability to this scenario was not tested.

## Summary

| Tool | Tray | CLI control of running instance | Remote wake | License | Confirmed |
|---|---|---|---|---|---|
| PowerToys Awake | ✓ | ✓ via `settings.json` | — | MIT | ✓ |
| CHerSun/NoSleep | ✓ | — | — | Unlicense | ✓ |
| StewardFurnace Caffeine | ✓ | — | — | MIT | ✓ |
| gershnik/keep-awake | — | ✓ via PID | — | BSD-3-Clause | ✓ |
| Zhorn Caffeine | ✓ | ? | — | proprietary | — |
| OpenCode plugins | — | — | — | varies | ✓ |
