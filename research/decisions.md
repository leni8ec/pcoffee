# Decision record: why a new tool

## Goals

1. **Local tray status and one-click toggle** for sleep hold, so the state is visible at a glance on Windows.
2. **Clean remote CLI from MacBook over SSH** to switch the already-running tray process, without `taskkill`, `schtasks`, services, or administrator rights.
3. **Remote power-on and power-off over the network**, so background AI agents (OpenBot, T3 Code, OpenCode) can run on the Windows PC and the PC can be woken and suspended from the Mac.
4. **Small, auditable, OpenSource-compliant implementation** with no heavy bundle and no copied code or icons.
5. **Room for future connectors** from program harnesses and IDEs (OpenCode, T3 Code, JetBrains) without changing the transport.

## Build-vs-buy verdict

No ready-made single tool satisfies all goals. The two closest candidates cover separate halves:

- **PowerToys Awake** satisfies remote switching of a running tray process via `--use-pt-config` and `settings.json`, but has no one-click tray toggle, no remote wake, and requires a heavyweight suite install (even if `PowerToys.Awake.exe` can be run alone).
- **gershnik/keep-awake** is clean for SSH sessions but has no tray icon.
- **CHerSun/NoSleep** has the best tray UX, but its `Program.cs` accepts only `--lang`, uses a mutex with a MessageBox, has no IPC and no config watcher, so it cannot be switched from SSH without killing and relaunching it.
- **OpenCode plugins** are either macOS/Linux only or lack a tray and manual control on Windows.

Combining ready-made pieces would leave two tray icons or a JSON-editing CLI. A single ~14 KB executable with tray + named-pipe IPC is simpler and cleaner.

## Why not use NoSleep as the base

NoSleep's tray is more convenient (one click, theme-aware icon, watched-app automation, Russian UI). However, remote CLI control is a hard requirement, and `Program.cs` proves it has no IPC: state is read once at startup, and a second instance only shows a MessageBox. Releasing and relaunching the process to toggle from SSH is exactly the `taskkill` workaround the user ruled out.

## Chosen design

- **CLI-first**: one C# executable split into small focused files (`src/Program.cs`, `src/TimeSpec.cs`, `src/TrayApp.cs`, `src/Icons.cs`, `src/Loc.cs`, `src/Native.cs`, `src/Pipe.cs`), C# 5, .NET Framework 4.8, `System.Drawing` + `System.Windows.Forms`; zero external packages. Strings live in embedded `src/lang/*.json`, parsed by a small flat-JSON reader in `Loc`.
- Sleep hold via `SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED[, ES_DISPLAY_REQUIRED])` on a dedicated thread that also clears it with `ES_CONTINUOUS`.
- Sleep/hibernate via `SetSuspendState` (`powrprof.dll`); shutdown/restart via `shutdown.exe`.
- IPC via a named pipe `Local\Pcoffee_<SID>` with plain-text lines; the client connects to the existing tray process, so the PID never changes.
- Tray icon is drawn at runtime (`Bitmap` + `GetHicon`); no third-party image assets.
- Remote wake is deliberately performed by an always-on LAN node (HomeServer), because a sleeping machine cannot receive a wake packet itself and VPN/TUN does not forward broadcast.

## OpenSource compliance

- MIT license with `LICENSE` and copyright header in `src/`.
- Original code and icon; no source or assets copied from Zhorn Caffeine, NoSleep, StewardFurnace, PowerToys, or gershnik/keep-awake.
- Only documented public Win32 APIs; no elevation, services, scheduled tasks, or forced termination of other processes.
- Documentation in English; local host identifiers and secrets kept only in gitignored `internal/` or `research/internal/`.

## Safety rules for tests

- Never run `sleep`, `hibernate`, `shutdown`, `restart`, or a real magic packet against the host or the always-on server for testing. A disposable VM is required for power-state tests; none existed on this machine (Hyper-V empty, VirtualBox with no VMs).
- Verify only state reads, `on`/`off`/`for` switches, same-PID IPC, and offline packet construction (`--dry-run`).
- Confirm the always-on server is still reachable before finishing.

## Future direction

Connectors for OpenCode, T3 Code, JetBrains, and similar tools are planned as `hold`/`release` leases keyed by client `id` with `ttl` expiry over the same named pipe. This is documented in `docs/architecture.md` as a design target and is intentionally not implemented yet.
