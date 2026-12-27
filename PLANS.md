# Plans

## Release 0.1.0 (local work complete)

- [x] Version 0.1.0 in sources, manifest, Scoop and WinGet manifests.
- [x] Tag-triggered release workflow builds, tests, packages, publishes `pcoffee.zip` with SLSA build provenance, and records the archive hash in Scoop and WinGet manifests on `main`.
- [x] WinGet manifests validated with `winget validate`.
- [x] Tests, GitHub Actions workflows, README (EN/RU) and rounded dialog screenshot.
- [ ] Publish repository `leni8ec/pcoffee` to GitHub and set About description + topics from [docs/research/keywords.md](docs/research/keywords.md).
- [ ] Push tag `v0.1.0`; verify the GitHub Release asset, provenance (`gh attestation verify`), and manifest-hash commit.
- [ ] Verify custom Scoop bucket install from the published release.

## Distribution backlog

- [ ] **Scoop Extras**: open issue, wait for approval, PR `bucket/pcoffee.json`, comment `/verify`; pipeline in [docs/research/distribution.md](docs/research/distribution.md#scoop-extras-submission).
- [ ] **WinGet**: after the GitHub Release exists, submit `winget/manifests/l/leni8ec/pcoffee/0.1.0/` to `microsoft/winget-pkgs`, complete CLA, wait for validation; pipeline in [docs/research/distribution.md](docs/research/distribution.md#submission-to-microsoftwinget-pkgs).
- [ ] **WinGet README**: restore the `Install with winget` section to `README.md` and `README.ru.md` only after the package is accepted in `microsoft/winget-pkgs`.
- [ ] **Future releases**: bump version in `src/Program.cs`, `src/app.manifest`, `bucket/pcoffee.json` and the WinGet manifests; push `main` and tag `v<version>`; the release workflow publishes the asset and updates both manifest hashes. After Extras and WinGet acceptance, submit updated manifests for new versions.
