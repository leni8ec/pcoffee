# Sleep-hold leases

Status: proposed future initiative, not implemented. Current behavior is owned by [behavior.md](../behavior.md); architecture is in [architecture.md](../architecture.md).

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
- Releasing on process exit is reliable only when the lease is bound to that process or refreshed by an integration; otherwise the TTL is the safety net.

## Interaction with the sleep timer

An active lease must not only block sleep immediately; it must also defer an armed sleep timer while work continues. If the user set `sleep 30` and a program is still working when the timer would fire, the sleep deadline moves later instead of cancelling either the work or the user's sleep intent. The sleep timer stays armed, and the lease is never cancelled just because the sleep deadline arrived.

Recommended behavior is **pause and resume**:

- The sleep timer keeps its remaining time while at least one lease is active. While paused, the sleep deadline is effectively shifted by the time spent under active leases.
- When the last lease ends, the remaining countdown resumes and sleep fires normally. If the timer was already due while held, sleep happens after the last lease releases (optionally after a short grace tick so the finish state is visible).
- Example: at 10:00 the user sets `sleep 30` (due 10:30). A program starts working at 10:10; 20 minutes remain. It works until 11:00; the countdown resumes and sleep fires at 11:20. Without a pause, the PC would have slept at 10:30; with a reset it would have waited until 11:30.

Alternatives considered:

- **Defer only:** keep the original 10:30 deadline, and when it is reached during a lease, sleep as soon as the last lease ends. Simpler, but gives no post-work wind-down and can sleep abruptly.
- **Reset the full duration:** after the last lease ends, restart the full 30 minutes. Predictable in isolation, but extends more than the actual work time and can keep the PC awake after short tasks.

Existing overlap rules for manual `hold` and `sleep` timers remain in [behavior.md](../behavior.md); leases add a separate postponement layer rather than deleting the sleep timer. How manual `release` or a tray click should override active leases, the exact tracked-app matching granularity, default TTL/renew intervals, and how paused countdown is displayed in status remain open decisions for implementation.

## Possible integrations

Agent harnesses such as OpenCode or T3 Code can call hold/release from start/finish hooks, JetBrains IDEs can use build/test events with an `id` such as `idea:<project>`, and arbitrary scripts can use the same mechanism through `pc`. Adding leases is intended to remain additive without changing the transport.
