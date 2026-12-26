# Project rules

- Never suspend, hibernate, shut down, or restart the host during verification without explicit permission.
- Stopping, rebuilding, and restarting the `pcoffee` tray process for verification is allowed without asking; do not interrupt unrelated user work.
- Timers may be started and cancelled for verification only when they cannot fire before being cancelled.
- Verification must not require administrator rights or external packages.
- Keep documentation focused on intent, contracts, and observable behavior; source code and scripts own implementation details.
