# Plans

## Release 0.1.0 (prepared locally)

- [x] Version 0.1.0 in sources, manifest, Scoop and WinGet manifests.
- [x] `dist/pcoffee.zip` packaged with matching SHA256 in Scoop and WinGet manifests.
- [x] WinGet manifests validated with `winget validate`.
- [x] Tests, GitHub Actions workflow, README (EN/RU) and rounded dialog screenshot.
- [ ] Publish repository `leni8ec/pcoffee` to GitHub and set About description + topics from [research/keywords.md](research/keywords.md).
- [ ] Create tag `v0.1.0` and GitHub Release with asset `pcoffee.zip`.
- [ ] Verify custom Scoop bucket install from the published release.

## Distribution backlog

- [ ] **Scoop Extras**: open issue, wait for approval, PR `bucket/pcoffee.json`, comment `/verify`; pipeline in [research/distribution.md](research/distribution.md#scoop-extras-submission).
- [ ] **WinGet**: after the GitHub Release exists, submit `winget/manifests/l/leni8ec/pcoffee/0.1.0/` to `microsoft/winget-pkgs`, complete CLA, wait for validation; pipeline in [research/distribution.md](research/distribution.md#submission-to-microsoftwinget-pkgs).
- [ ] **WinGet README**: restore the `Install with winget` section to `README.md` and `README.ru.md` only after the package is accepted in `microsoft/winget-pkgs`.
- [ ] **Future releases**: bump version in `src/Program.cs`, `src/app.manifest`, `bucket/pcoffee.json` and the WinGet manifests; run `scripts/package.ps1`; update both manifest hashes from the printed SHA256 without rebuilding the uploaded archive; tag and publish the GitHub Release. After Extras and WinGet acceptance, submit updated manifests for new versions.
- [ ] **Release provenance**: replace manual asset upload with a tag-triggered GitHub Actions release workflow that builds from the tag, attaches the zip and emits SLSA build provenance (`actions/attest-build-provenance`, verifiable via `gh attestation verify`); add signed/protected tags and consider Authenticode signing.
