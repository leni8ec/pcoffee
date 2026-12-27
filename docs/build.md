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

The manifest enables PerMonitorV2 DPI awareness. Close the running tray (`pc tray exit`) before rebuilding: Windows locks a running executable.

## Local install

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1
```

The script adds `bin` to the user `PATH` and starts the tray. For autostart at logon, place a shortcut to `pcoffee.exe --tray` in `shell:startup` or create a logon task in Task Scheduler.

The repository root is a Scoop bucket: `bucket/pcoffee.json` installs both `pcoffee.exe` and `pc.exe` from the `pcoffee.zip` GitHub release asset. Release packaging must ship both executables and keep the manifest hashes in sync with the uploaded archive.

## Release archive

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\package.ps1
```

The script builds the executables and writes `dist\pcoffee.zip` (`pcoffee.exe`, `pc.exe`, `LICENSE`), then prints its SHA256. Update `bucket/pcoffee.json` and the WinGet installer manifest with that hash and upload the same archive as the GitHub Release asset. Full checklist and submission pipelines: [research/distribution.md](../research/distribution.md).

## Tests

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\run-tests.ps1
```

The test script builds and runs the dependency-free test harness without touching the running tray.

## Continuous integration

`.github/workflows/tests.yml` runs `scripts\build.ps1` and `tests\run-tests.ps1` on `windows-latest` for every push and pull request.
