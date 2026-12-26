# Architecture

How pcoffee is built: components, state storage, IPC, and extension points. Behavior and command semantics are in [behavior.md](behavior.md); interface and visual norms are in [style.md](style.md) and [icons.md](icons.md).

## Design

CLI-first: one executable, no background service, no elevation for normal operation, no `schtasks` except the admin-only `awake` wake timer, and no forced termination of other processes. State transitions are plain-text commands over a Windows named pipe `Local\Pcoffee_<SID>` scoped to the current user SID. The tray is a view and quick toggle over the same state; there are no GUI-only state transitions.

## Components

- `src/Program.cs` - entry point, CLI argument handling, help, power commands, Wake-on-LAN packet construction and broadcast discovery.
- `src/TimeSpec.cs` - relative-duration and clock-time parsing shared by CLI and tray.
- `src/TrayApp.cs` - `TrayContext` (ApplicationContext): state fields, transition logic, `HoldLoop`, context menu, named-pipe server.
- `src/Icons.cs` - tray icon rendering; see [icons.md](icons.md).
- `src/TimePickerForm.cs` - WinForms dialog for entering hours and minutes; see [style.md](style.md).
- `src/Loc.cs` - localization loader for embedded `src/lang/*.json` (flat JSON string maps) and key-value settings persistence.
- `src/Native.cs` - Win32 P/Invoke (`SetThreadExecutionState`, `SetSuspendState`).
- `src/Pipe.cs` - pipe name and client helper.
- `src/WakeTimer.cs` - admin-only Task Scheduler wake timer (`WakeToRun=true`).
- `src/app.manifest` - PerMonitorV2 DPI awareness.

## State and mechanisms

`TrayContext` holds `_awake`, `_holdUntil`, `_wakeAt`, `_sleepAt`, and `_displayOn`. State changes and UI updates run on the WinForms UI thread: pipe commands are marshaled with `Control.Invoke`, and `HoldLoop` posts due-timer checks with `BeginInvoke`. `ApplyState` commits a transition and signals the hold thread.

Sleep hold is owned by the dedicated `HoldLoop` thread, which calls `SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED[, ES_DISPLAY_REQUIRED])` while awake and `ES_CONTINUOUS` otherwise; no other thread calls `SetThreadExecutionState`. Sleep and hibernate call `SetSuspendState` from `powrprof.dll`. Wake-on-LAN is a 102-byte UDP port 9 magic packet to broadcasts derived from local network interfaces (plus limited broadcast `255.255.255.255`).

IPC is a one-request / one-reply line over the named pipe; replies may be multiline and are read until EOF. Adding a language means adding `src/lang/<code>.json` with the same keys as `en.json`; `scripts/build.ps1` embeds all files automatically.

## Future connectors (OpenCode, T3 Code, JetBrains, ...)

The tray is meant to become an arbiter of **sleep-hold leases** rather than a single global flag. Each program holds its own lease and releases only that lease.

Planned forward-compatible extension of the same pipe, using JSON lines with `"v":1`:

```json
{"v":1,"cmd":"hold","id":"opencode","ttl":300,"reason":"agent run"}
{"v":1,"cmd":"release","id":"opencode"}
{"v":1,"cmd":"status"}
```

Arbiter rules:

- The PC stays awake if there is at least one active lease **or** the manual tray toggle is on.
- `ttl` (seconds) expires a lease automatically if a connector crashes.
- `release` removes only the lease with the given `id`.
- `status` returns active `id`s, the manual state, and the combined verdict.
- The pipe name is scoped to the current user SID, so there is no leakage between user accounts.

Possible attachment points: agent harnesses (OpenCode, T3 Code) via start/finish hooks, JetBrains IDEs via build/test events with an `id` such as `idea:<project>`, or any script via `pc`. This is a design target, not an implemented API; adding JSON lines and leases is an additive change inside `TrayContext.Handle` with no transport change.
