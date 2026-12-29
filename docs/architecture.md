# Architecture

What pcoffee is, which boundaries it keeps, and the durable contracts around its components. User-visible behavior is in [behavior.md](behavior.md); presentation norms in [style.md](style.md) and [icons.md](icons.md); build and install in [build.md](build.md); source code owns implementation details.

## Intent

Product intent: a small Windows tray utility and CLI that hold sleep, schedule sleep/wake, and send Wake-on-LAN locally or over SSH. Engineering constraints such as dependencies, elevation, and API usage are project rules in [AGENTS.md](../AGENTS.md).

- Provide GUI and console executables from the same sources: double-clicking the tray executable opens the tray without a console window, while CLI commands run synchronously in terminals, pipes, and SSH.
- The CLI starts the companion tray executable when needed; both share the same control endpoint and user state.
- Keep control CLI-first: the tray is a view and a quick toggle over the same state, with no GUI-only state transitions.
- Support local use, remote control over SSH, and Wake-on-LAN from another LAN host.
- Keep state scoped to the Windows user; other accounts must not control or observe it.

## Responsibilities

- **CLI entry**: parse arguments and help, run power actions and Wake-on-LAN, start the tray when asked, forward timer and lease commands to the running tray, and wrap commands under a PID-bound lease.
- **Tray**: own timer state and transitions, menu, icon, tooltip, wake-timer scheduling, the sleep-hold lease registry, watched-program polling, and the local control endpoint.
- **Time input**: share one interpretation of relative durations and clock times between CLI and tray; provide a picker for custom values.
- **Wake timer**: schedule an operating-system wake event when permitted by elevation; keep tray state honest when the event cannot be removed.
- **Preferences and localization**: persist language, icon theme, remembered relative durations, lease sleep mode, and watched programs per user; load embedded language maps with English fallback.
- **Autostart**: manage the current user's Windows `Run` registry entry for the tray executable, exposed through the tray menu and `pc tray autostart add|remove`.
- **Icons**: render state indicators according to [icons.md](icons.md).

## Invariants

- Timer windows never overlap as described in [behavior.md](behavior.md); a new timer wins, and manual release or click cancellation clears timers subject to the wake-timer elevation limit.
- A sleep hold is released for every cancellation path, including CLI, tray click, timer expiry, lease release or expiry, and application exit.
- The PC stays awake while the manual hold is on or at least one lease is active; releasing one lease by ID must not affect other leases or the manual hold. Manual CLI `release` clears every lease, while the tray toggle/left-click only controls the manual hold and local timers and never clears leases; an active lease locks tray-off and shows a lock badge on the icon.
- An armed sleep timer due while a lease is active stays armed instead of firing; when the last lease ends it is rescheduled according to the configured mode (`prolong` with the Windows system sleep timeout read from the active power plan, or `soon` after the 5-second grace tick).
- Lease TTL expiry is the safety net for crashed or unreachable clients; no lease may outlive its TTL, and watched leases follow running full-path matches only.
- State changes and UI updates are serialized; background loops only request transitions and must not kill the control endpoint on a malformed or failing command.
- CLI and tray share the same time grammar, exit codes, and localized messages; a missing translation falls back to English instead of showing a raw key.
- Preferences are advisory: missing, stale, or malformed values fall back to defaults and never block startup.

## Control endpoint

- The tray accepts one command per connection with one reply; replies may contain multiple lines.
- The endpoint is local and per-user, so separate accounts cannot interfere.
- Plain-text commands cover status, hold, sleep, awake, display, theme, language, tray start/exit/autostart, purge, and other power actions; invalid input returns a localized error reply and a non-zero CLI exit code.
- Lease commands are additive JSON lines with `"v":1` (`hold`, `release`, `status`) on the same endpoint; requests carry `id`, optional `ttl` in seconds and `reason`, and replies are single-line JSON with `ok` or `error`. Behavior is owned by [behavior.md](behavior.md#sleep-hold-leases).
- `pc help` renders the full flat grouped command list from localized resources; `pc help <command>` filters lines for a real command. System sleep timeout is read through documented Windows power APIs (`PowerGetActiveScheme`, `PowerReadACValueIndex`/`PowerReadDCValueIndex`).
