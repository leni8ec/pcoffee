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
- [ ] **WinGet acceptance follow-up**: after the package is accepted in `microsoft/winget-pkgs`, restore the `Install with winget` section to `README.md` and `README.ru.md`, mark this item done, add the repository secret `WINGET_TOKEN` (classic GitHub PAT with `public_repo` scope), and verify that the next release's `Submit WinGet update` workflow step opens the update PR automatically. The workflow step is already implemented in `.github/workflows/release.yml` and skips while the package is not yet in `winget-pkgs`.
- [ ] **Future releases**: bump version in `src/Program.cs`, `src/app.manifest`, `bucket/pcoffee.json` and the WinGet manifests; push `main` and tag `v<version>`; the release workflow publishes the asset, updates both manifest hashes, and (after WinGet acceptance with `WINGET_TOKEN` configured) submits the WinGet version-update PR with `wingetcreate`. Manual `wingetcreate update` remains only as a fallback if the workflow submission fails. After Extras acceptance, Excavator updates Scoop Extras automatically.
