# Project rules

## Session and verification

- Never suspend, hibernate, shut down, or restart the host during verification without explicit permission.
- Stopping, rebuilding, and restarting the `pcoffee` tray and CLI processes for verification is allowed without asking; do not interrupt unrelated user work.
- Timers may be started and cancelled for verification only when they cannot fire before being cancelled.
- Verification must not require administrator rights or external packages.
- Automated tests must never launch subagents or make real AI-model calls.

## Engineering constraints

- License: MIT; new source files carry a compatible license. Keep code and icons original, cite borrowed ideas, and never include GPL code.
- Use documented public Windows APIs only. Normal operation needs no elevation, no background services, and no forced termination of other processes; administrator rights are limited to the optional wake timer and removing its task.
- Keep the distribution dependency-free: built-in .NET Framework 4.8 compiler plus WinForms and System.Drawing only; no NuGet, SDK, or Visual Studio.
- All user-visible strings live in `src/lang/*.json`; keep language key sets identical with `description` and `help` last, fall back to English, and do not hardcode UI strings.
- Command naming: `pc` reads as personal computer, so avoid names that sound like OS power or cleanup actions (`start`, `stop`, `off`, `clear`) or ambiguous aliases. Name commands after the concrete pcoffee action or object, and list the full command before its alias (`pc status | st`).
- Write documentation in English; the README may be Russian. Documentation owns intent, contracts, and observable behavior; implementation details stay in source and scripts. Do not duplicate these project rules in documentation.
- Add tests for real user scenarios and boundary cases, not coverage for its own sake. Tests must not depend on a running tray or modify user preferences.

## Documentation

- Documentation map: [INDEX.md](INDEX.md).
