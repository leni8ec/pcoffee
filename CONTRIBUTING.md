# Contributing to pcoffee

## OpenSource rules

- The project is licensed under MIT ([LICENSE](LICENSE)). Any new source file must carry the same license or a compatible one.
- Write original code and original icons. Do not copy source, icons, or resources from Zhorn Caffeine, NoSleep, StewardFurnace, PowerToys, or any other project evaluated in `research/`. If an idea is borrowed, cite its source in a comment and never include GPL code in this MIT project.
- Use documented public Windows APIs only. Normal operation needs no elevation; only the optional `awake` wake timer uses Task Scheduler with administrator rights. No background services, no killing unrelated processes.
- Documentation is written in English; tray and CLI strings live in `src/lang/*.json` (English and Russian) and are embedded at build time. Add a new `<code>.json` with the same keys to add a language; do not hardcode UI strings in C#.
- Documentation states intent, contracts, and observable behavior; implementation details stay in source code and scripts.
- Follow [docs/behavior.md](docs/behavior.md) for semantics, [docs/style.md](docs/style.md) for interface layout, [docs/icons.md](docs/icons.md) for icon rules, and [AGENTS.md](AGENTS.md) for verification safety.

## Build and verification

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\run-tests.ps1
```

The tray process may be stopped, rebuilt, and restarted for verification. Timer commands may be toggled only when they cannot fire before being cancelled; verify magic packet construction with `--dry-run` and state changes in the same PID over the named pipe.

**Never test `sleep`, `hibernate`, `shutdown`, `restart`, or a real magic packet against the host or the always-on server.** Use a disposable virtual machine for power-state tests.

## Before opening a PR

- The code compiles with `csc.exe` without warnings.
- The test script passes.
- Commands require no administrator privileges.
- `README.md`, `docs/behavior.md`, `docs/style.md`, `docs/icons.md`, `docs/architecture.md`, and `docs/build.md` match the actual program.
- `internal/`, `research/internal/`, `bin/`, local IP/MAC addresses, and keys are not committed.
