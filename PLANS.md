# Plans

## Release 0.1.0 (published)

- [x] Version 0.1.0 in sources, manifest, Scoop and WinGet manifests.
- [x] Tag-triggered release workflow builds, tests, packages, publishes `pcoffee.zip` with SLSA build provenance, and records the archive hash in Scoop and WinGet manifests on `main`.
- [x] WinGet manifests validated with `winget validate`.
- [x] Tests, GitHub Actions workflows, README (EN/RU) and rounded dialog screenshot.
- [x] Publish repository `leni8ec/pcoffee` to GitHub and set About description + topics from [docs/research/keywords.md](docs/research/keywords.md).
- [x] Push tag `v0.1.0`; verify the GitHub Release asset, provenance (`gh attestation verify`), and manifest-hash commit.
- [x] Verify custom Scoop bucket install from the published release.

## Distribution backlog

- [ ] **Scoop Extras**: package-request criteria require a reasonably well-known project (for GitHub, at least 100 stars and/or 50 forks); the repository currently has 0 stars and 0 forks. Revisit when it meets the criteria or maintainers accept an exception; open issue, wait for approval, then PR `bucket/pcoffee.json` and comment `/verify`. Pipeline: [docs/research/distribution.md](docs/research/distribution.md#scoop-extras-submission).
- [ ] **WinGet**: open PR https://github.com/microsoft/winget-pkgs/pull/518743; complete the Microsoft CLA if prompted, wait for validation and acceptance. Pipeline: [docs/research/distribution.md](docs/research/distribution.md#submission-to-microsoftwinget-pkgs).
- [ ] **WinGet acceptance follow-up**: do not change the release workflow before the package is accepted. Once it is accepted in `microsoft/winget-pkgs`, restore the `Install with winget` section to `README.md` and `README.ru.md`, then update `PLANS.md`, `docs/build.md`, `docs/research/distribution.md`, and `.github/workflows/release.yml` so future releases submit the WinGet version-update PR automatically (for example with `wingetcreate`) or document the manual submission step explicitly. Any automated submission must fail the workflow visibly on missing credentials or submission errors, never skip silently.
- [ ] **Future releases**: bump version in `src/Program.cs`, `src/app.manifest`, `bucket/pcoffee.json` and the WinGet manifests; push `main` and tag `v<version>`; the release workflow publishes the asset, generates changelog notes from `feat`/`fix`/`perf` commits (features first, then fixes, then performance; newest first; closing `#123` references appended), and updates both manifest hashes. WinGet does not auto-update from GitHub Releases: after WinGet acceptance, every release must also submit the updated manifest to `microsoft/winget-pkgs` through the updated release pipeline or manual `wingetcreate` PR. After Extras acceptance, Excavator updates Scoop Extras automatically.
