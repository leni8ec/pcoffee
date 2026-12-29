# Sleep-hold leases

Status: implemented. User-visible behavior is owned by [behavior.md](../behavior.md#sleep-hold-leases); architecture is in [architecture.md](../architecture.md). This note keeps the rationale and the resolved implementation decisions.

## Concept

Today the tray keeps one manual sleep hold. A lease model would let each program request its own temporary keep-awake hold instead of sharing one global flag. The lease protocol is an internal pcoffee contract, not a new external standard: existing programs do not need to know about pcoffee, and integrations are thin adapters, hooks, or wrappers that call the same control endpoint.

- Each program or watched source registers a lease with an `id` and optional `ttl` in seconds. The PC stays awake if at least one lease is active **or** the manual tray toggle is on.
- `release` removes only the lease with the given `id`, so one program finishing does not cancel another program's hold.
- Repeating `hold` with the same `id` refreshes its `ttl`; `ttl` expires a lease automatically if a program crashes or exits without releasing it.
- `status` returns active lease `id`s, the manual state, and the combined verdict.

## Forward-compatible control shape

Leases would remain additive over the existing control endpoint using JSON lines with `"v":1`:

```json
{"v":1,"cmd":"hold","id":"opencode","ttl":300,"reason":"agent run"}
{"v":1,"cmd":"release","id":"opencode"}
{"v":1,"cmd":"status"}
```

## How programs can be tracked

Three complementary mechanisms cover different levels of integration without requiring a universal application standard:

1. **Explicit leases through adapters (accurate for agents and IDEs).** OpenCode, T3 Code, or another harness calls `hold` when a task starts, refreshes the lease while work continues, and calls `release` when it finishes. The integration can be a plugin, hook, MCP tool, or script. The pcoffee side stays generic; each integration is a small adapter for an existing extension point. This is the only mechanism that knows the difference between "open" and "working".
2. **Watched programs by process presence (coarse, no integration).** A user-configured watched list maps an executable path or name to a synthetic lease. The tray periodically checks whether the process is running and shows each configured entry as running or not running. Matching by full executable path and tracking PIDs avoids name collisions and catches multiple instances; launchers and child workers may need their own entries or a process-tree rule. This works without hooks for tools where being open means active (downloads, encoding, long builds, servers), but not for deciding whether an open IDE or waiting agent is actually busy. The UI should offer adding from a running-process picker, not a toggle for every system process.
3. **PID-bound wrapper (no application changes).** A launcher wrapper starts a command and holds a lease bound to the child PID, releasing it on process exit or using a heartbeat. The existing research found the same direction in PowerToys Awake (`--pid`, `--use-parent-pid`) and `keep-awake` (`list`/`stop <pid>`); see [candidates.md](../research/candidates.md). It covers arbitrary CLI tools launched through the wrapper but still treats process lifetime as activity.

## Limits of automatic detection

- Windows exposes process enumeration and process properties, but no public API that reports whether an arbitrary application is doing useful work. A process being alive is not proof of activity: an open IDE may sit idle all night, and an AI agent waiting on a model response or on the user can use almost no CPU or I/O.
- Resource-sampling heuristics (CPU, disk, network, window focus) are unreliable for short bursts, remote API waits, background helpers, and applications with several processes. They would add polling cost and false positives/negatives.
- The same executable can have several instances; installers and launchers spawn worker processes; elevated or protected processes may hide details from a non-elevated tray. These limits make process watching opt-in and coarse.
- A long-lived agent session often remains open after its task finishes, so process presence alone would keep holding after work ends. An integration must release its lease on the task-finish event while the session process stays open.
- Releasing on process exit is reliable only when the lease is bound to that process or refreshed by an integration; otherwise the TTL is the safety net.

## Interaction with the sleep timer

An active lease must not only block sleep immediately; it must also defer an armed sleep timer while work continues. If the user set `sleep 30` and a program is still working when the timer would fire, the sleep action must not cancel the lease or discard the user's sleep intent. The sleep timer stays armed while leases hold sleep off.

Two configurable modes:

- **Prolong (default, `prolong`):** when the last lease ends, the deferred sleep is extended by the Windows `Sleep after` timeout from the active power plan for the current power source (falls back to the other power rail or 30 minutes when never/unavailable). The menu label shows the actual duration, e.g. `prolong (1 h)`. If Windows is configured for 30 minutes and a program works from 10:10 to 11:00, the PC stays awake until 11:30.
- **Soon after work (`soon`):** when the last lease ends, an armed sleep timer fires after 5 seconds instead of granting a new window. This keeps the "sleep as soon as the work finishes" behavior available as an explicit preference.

Example: at 10:00 the user sets `sleep 30` (due 10:30) and Windows sleep timeout is 30 minutes. A program works from 10:10 to 11:00. With **prolong**, sleep is extended to 11:30; with **soon**, it fires 5 seconds after 11:00.

Existing overlap rules for manual `hold` and `sleep` timers remain in [behavior.md](../behavior.md); leases add a separate postponement layer rather than deleting the sleep timer.

## Resolved implementation decisions (2026-12-29)

- **Manual override and icon lock:** explicit CLI `release` clears manual hold, timers, and all leases. The tray toggle/left-click controls only the manual hold and local timers and never clears leases; while a lease holds sleep it is locked (tray-off is a no-op when only leases hold) and the icon shows a lock badge in color and mono themes. Per-ID lease `release` removes only that lease. `hold reset` clears only the manual hold timer.
- **Watched matching:** configured entries match the exact full executable path case-insensitively and track any running PIDs, checked once a minute (process presence only, not real activity; dialogs say so explicitly); synthetic lease ID is `watch:<full path>`. Adding uses a running-process picker; unreadable/elevated process paths are skipped. `Clear all` removes every watched program from the `Leases` submenu and the watched-programs dialog. Dialog positions are remembered.
- **Persistence:** watched paths live as `watched.0`, `watched.1`, ..., dialog positions as `watched_x`/`watched_y` and `picker_x`/`picker_y`, and the sleep-after-work mode as `leasesleepmode` in `settings.txt`; defaults are no watched entries and `prolong`; legacy `countdown`/`restart`/`fresh`/`grace` values normalize on load.
- **Prolong interval:** the `prolong` mode (default) extends by the Windows system sleep timeout read from the active power plan; the label shows it as `prolong (<formatted time>)`. `soon` sleeps 5 seconds after the last lease ends. The `Leases` submenu stays open while toggling the mode.
- **Wrapper defaults:** `pc lease run` uses `run:<child-pid>` as default ID, a 300-second TTL renewed at half the TTL, releases on exit, and propagates the child exit code.
- **Protocol replies:** single-line JSON with `v`, `ok`, and `error` on failure; `hold` includes `id`/`ttl`/`expiresIn`, `release` includes `id`/`released`, and `status` includes `manual`, `combined`, and `leases` with `source`.

## Possible integrations

Agent harnesses such as OpenCode or T3 Code can call hold/release from start/finish hooks, JetBrains IDEs can use build/test events with an `id` such as `idea:<project>`, and arbitrary scripts can use the same mechanism through `pc`. Adding leases is intended to remain additive without changing the transport.
