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

The script adds `bin` to the user `PATH` and starts the tray. For autostart at Windows sign-in, run `pc tray autostart add` or enable the top-level `Autostart` item in the tray menu; this writes the current user's `Run` registry value without elevation.

The repository root is a Scoop bucket: `bucket/pcoffee.json` installs both `pcoffee.exe` and `pc.exe` from the `pcoffee.zip` GitHub release asset. Release packaging must ship both executables and keep the manifest hashes in sync with the uploaded archive.

## Release archive

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\package.ps1
```

The script builds the executables and writes `dist\pcoffee.zip` (`pcoffee.exe`, `pc.exe`, `LICENSE`), then prints its SHA256. Use it for local builds and testing; release publication is automated from tags.

## Release workflow

Pushing a `v<major>.<minor>.<patch>` tag triggers `.github/workflows/release.yml`. The workflow verifies the tag against `src/Program.cs`, `src/app.manifest`, `bucket/pcoffee.json`, and the WinGet installer manifest; builds and tests the tagged commit; packages `dist\pcoffee.zip`; generates SLSA build provenance with `actions/attest@v4`; generates GitHub Release notes with `scripts\release-notes.ps1`; publishes `pcoffee.zip` to the GitHub Release; and commits its SHA256 into `bucket/pcoffee.json` and the WinGet installer manifest on `main`. Release notes include `feat` commits first, then `fix`, then `perf`, each newest first since the previous `v*` tag; other conventional types and internal scopes (`docs`, `research`, `initiative`, `release`, `plans`, `ci`, `test`) are omitted. If a commit body contains a closing reference (`Closes`, `Fixes`, or `Resolves` followed by `#123`), the entry gets `(#123)` appended.

Verify a published release:

```powershell
gh release download v0.1.0 --pattern pcoffee.zip --dir dist
gh attestation verify dist\pcoffee.zip --repo leni8ec/pcoffee
```

Full checklist and submission pipelines: [research/distribution.md](research/distribution.md).

## Tests

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\run-tests.ps1
```

The test script builds and runs the dependency-free test harness without touching the running tray.

## Continuous integration

- `.github/workflows/tests.yml` runs `scripts\build.ps1` and `tests\run-tests.ps1` on `windows-latest` for every push to `main`, pull request, and manual dispatch.
- `.github/workflows/release.yml` runs on `v*` tags and publishes the GitHub Release with build provenance; see [Release workflow](#release-workflow).
