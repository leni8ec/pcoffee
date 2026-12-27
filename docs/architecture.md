# Architecture

What pcoffee is, which boundaries it keeps, and what future extensions may rely on. User-visible behavior is in [behavior.md](behavior.md); presentation norms in [style.md](style.md) and [icons.md](icons.md); build and install in [build.md](build.md); source code owns implementation details.

## Intent

Product intent: a small Windows tray utility and CLI that hold sleep, schedule sleep/wake, and send Wake-on-LAN locally or over SSH. Engineering constraints such as dependencies, elevation, and API usage are project rules in [AGENTS.md](../AGENTS.md).

- Provide GUI and console executables from the same sources: double-clicking the tray executable opens the tray without a console window, while CLI commands run synchronously in terminals, pipes, and SSH.
- The CLI starts the companion tray executable when needed; both share the same control endpoint and user state.
- Keep control CLI-first: the tray is a view and a quick toggle over the same state, with no GUI-only state transitions.
- Support local use, remote control over SSH, and Wake-on-LAN from another LAN host.
- Keep state scoped to the Windows user; other accounts must not control or observe it.

## Responsibilities

- **CLI entry**: parse arguments and help, run power actions and Wake-on-LAN, start the tray when asked, and forward timer commands to the running tray.
- **Tray**: own timer state and transitions, menu, icon, tooltip, wake-timer scheduling, and the local control endpoint.
- **Time input**: share one interpretation of relative durations and clock times between CLI and tray; provide a picker for custom values.
- **Wake timer**: schedule an operating-system wake event when permitted by elevation; keep tray state honest when the event cannot be removed.
- **Preferences and localization**: persist language, icon theme, and remembered relative durations per user; load embedded language maps with English fallback.
- **Icons**: render state indicators according to [icons.md](icons.md).

## Invariants

- Timer windows never overlap as described in [behavior.md](behavior.md); a new timer wins, and manual release or click cancellation clears timers subject to the wake-timer elevation limit.
- A sleep hold is released for every cancellation path, including CLI, tray click, timer expiry, and application exit.
- State changes and UI updates are serialized; background loops only request transitions and must not kill the control endpoint on a malformed or failing command.
- CLI and tray share the same time grammar, exit codes, and localized messages; a missing translation falls back to English instead of showing a raw key.
- Preferences are advisory: missing, stale, or malformed values fall back to defaults and never block startup.

## Control endpoint

- The tray accepts one command per connection with one reply; replies may contain multiple lines.
- The endpoint is local and per-user, so separate accounts cannot interfere.
- Supported commands cover status, hold, sleep, awake, display, theme, language, tray start/exit, purge, and other power actions; invalid input returns a localized error reply and a non-zero CLI exit code.

## Future extension: sleep-hold leases

The tray is intended to become an arbiter of sleep-hold **leases** rather than only a global flag. Each program holds its own lease and releases only that lease.

Planned forward-compatible extension over the same endpoint, using JSON lines with `"v":1`:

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

Possible attachment points: agent harnesses (OpenCode, T3 Code) via start/finish hooks, JetBrains IDEs via build/test events with an `id` such as `idea:<project>`, or any script via `pc`. This is a design target, not an implemented API; adding leases is intended to remain additive without changing the transport.
