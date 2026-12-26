# Building

## Requirements

- Windows 10/11 with the built-in .NET Framework 4.8 compiler. Dependency and tooling constraints are in [AGENTS.md](../AGENTS.md).

## Build

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1
```

The script discovers sources, language files, and icon resources automatically, so adding a language file is enough to extend localization. Both executables are compiled from the same sources:

- `bin\pcoffee.exe` — GUI-subsystem executable; double-clicking it starts the tray without a console window.
- `bin\pc.exe` — console-subsystem CLI; synchronous output works in terminals, pipes, and SSH. With no arguments it prints help.

The manifest enables PerMonitorV2 DPI awareness. Close the running tray (`pc exit`) before rebuilding: Windows locks a running executable.

## Local install

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1
```

The script adds `bin` to the user `PATH` and starts the tray. For autostart at logon, place a shortcut to `pcoffee.exe --tray` in `shell:startup` or create a logon task in Task Scheduler.

Scoop exposes both `pcoffee.exe` and `pc.exe` from `scoop/pcoffee.json`; release packaging must ship both files and replace the manifest's placeholder hash.

## Tests

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\run-tests.ps1
```

The test script builds and runs the dependency-free test harness without touching the running tray.
