# Release and distribution pipeline

This note records the release steps and the submission pipelines for Scoop and WinGet. Verified against official documentation on 2026-12-27.

## Release checklist (current: 0.2.0)

1. Bump the version in `src/Program.cs`, `src/app.manifest`, `bucket/pcoffee.json`, `winget/manifests/l/leni8ec/pcoffee/<version>/leni8ec.pcoffee.installer.yaml` and `README` if it is mentioned. Keep release URLs pointed at `v<version>`.
2. Validate the WinGet manifests locally:
   ```powershell
   winget validate --manifest winget\manifests\l\leni8ec\pcoffee\0.2.0
   ```
3. Commit and push `main`, then push the release tag:
   ```powershell
   git tag v0.2.0
   git push origin main
   git push origin v0.2.0
   ```
4. `.github/workflows/release.yml` runs on the tag. It verifies the tag against the version metadata, builds and tests the tagged commit, packages `dist\pcoffee.zip` containing `pcoffee.exe`, `pc.exe`, and `LICENSE`, generates SLSA build provenance with `actions/attest@v4`, generates GitHub Release notes from `feat`/`fix` commits since the previous `v*` tag via `scripts\release-notes.ps1`, publishes `pcoffee.zip` to the GitHub Release, and commits its SHA256 into `bucket/pcoffee.json` and the WinGet installer manifest on `main`. Release notes show `Features` first, then `Fixes`, then `Performance Improvements`, each newest commit first, and omit other conventional types and internal scopes (`docs`, `research`, `initiative`, `release`, `plans`, `ci`, `test`). Closing references in commit bodies (`Closes`/`Fixes`/`Resolves` + `#123`) are appended to the entry as `(#123)`. The asset URL is:
   `https://github.com/leni8ec/pcoffee/releases/download/v0.2.0/pcoffee.zip`
5. Verify the published release and its attestation:
   ```powershell
   gh release view v0.2.0
   gh release download v0.2.0 --pattern pcoffee.zip --dir dist
   gh attestation verify dist\pcoffee.zip --repo leni8ec/pcoffee
   ```
   Confirm that the manifest-hash commit on `main` matches the downloaded archive. `scripts\package.ps1` remains available for local builds and testing; it is not used for manual upload.

## Supply-chain trust and release provenance

- The tag-triggered workflow builds `pcoffee.zip` from the tagged source on a GitHub-hosted runner and attaches a signed SLSA build provenance attestation via `actions/attest@v4` (see [actions/attest](https://github.com/actions/attest) and [GitHub artifact attestations](https://docs.github.com/en/actions/how-tos/secure-your-work/use-artifact-attestations/use-artifact-attestations)). The attestation binds the archive digest to the repository, commit, tag, and workflow run and is verifiable with `gh attestation verify pcoffee.zip --repo leni8ec/pcoffee`.
- The SHA256 in `bucket/pcoffee.json` and the WinGet installer manifest pins the exact archive (integrity); the attestation proves it was built from the tagged source by the release workflow (provenance). WinGet validation runs security/PUA scans, not a reproducibility proof.
- The release job requests `contents: write`, `id-token: write`, and `attestations: write`. Because local and GitHub-hosted compiler and zip outputs are not byte-identical, the workflow commits the built archive's SHA256 into both manifests on `main` after publishing the release.
- Optional future hardening: Authenticode signing requires a code-signing certificate; protected/signed tags and immutable releases are GitHub repository settings. None of these is required for the workflow provenance path.

## GitHub Actions, builds and releases

- `.github/workflows/tests.yml` runs `scripts\build.ps1` and `tests\run-tests.ps1` on `windows-latest` for pushes to `main`, every pull request, and manual dispatches. The job is named `build-and-test`.
- `.github/workflows/release.yml` runs on `v*` tags. The job `release` verifies tag metadata, builds, tests, packages, attests, generates release notes from `feat`/`fix` commits, publishes the GitHub Release asset, and records the archive hash in the Scoop and WinGet manifests on `main`.
- `scripts\build.ps1` builds into ignored `bin\`, and `scripts\package.ps1` writes ignored `dist\pcoffee.zip`; binaries are not committed, while source and manifests are. For public repositories standard GitHub-hosted runners and release assets are free within GitHub's fair-use limits; private repositories consume included Actions minutes/storage.
- Decision: do not enable PR-gating branch protection on `main`. Solo development pushes `main` directly as rolling latest; stable releases are immutable tags (`v0.1.0`, `v0.2.0`) with the tested `pcoffee.zip` asset. CI runs on every push and PR and reports status, but does not block direct pushes. The release workflow also pushes its manifest-hash commit directly to `main`; requiring pull requests would block that automation. If external contributors make PR gating desirable later, enable "Require a pull request before merging" plus required status check `build-and-test`, and adjust the release-workflow push accordingly.

## Scoop

### Custom bucket (this repository)

The repository root is a Scoop bucket: `bucket/pcoffee.json`. The manifest exposes `pc.exe` as both `pc` and `pcoffee` CLI commands and prints install notes pointing to the short `pc` alias. Once the GitHub Release exists:

```powershell
scoop bucket add pcoffee https://github.com/leni8ec/pcoffee
scoop install pcoffee
```

Test `pcoffee` (tray shortcut) and `pc status` (CLI), then `scoop uninstall pcoffee` and `scoop bucket rm pcoffee` if needed. Verified on 2026-12-27 with Scoop v0.6.0: install checked the SHA256, created both shims, `pc help` and `pc status` worked, and uninstall/bucket removal left the environment clean. `checkver` (`github`) and `autoupdate` keep the manifest updatable from GitHub releases.

### Scoop Extras submission

Source: [Scoop contribution guidelines](https://github.com/ScoopInstaller/.github/blob/main/.github/CONTRIBUTING.md), [Extras README](https://github.com/ScoopInstaller/Extras), and the Extras package-request issue form.

1. Open an issue in `ScoopInstaller/Extras` proposing the new package with details; maintainers explicitly do not welcome random PRs without an accepted issue. Wait for approval. The package-request form requires a reasonably well-known, widely used project (for GitHub projects, at least 100 stars and/or 50 forks); pcoffee currently has 0 stars and 0 forks, so submission is blocked until it meets the criteria or maintainers accept an exception (tracked as D3 in [PLANS.md](../../PLANS.md)).
2. Fork `ScoopInstaller/Extras`, create a branch from `master`, and add `bucket/pcoffee.json` (same manifest as in this repository's `bucket/`).
3. Manifest requirements already matched: field order (`version`, `description`, `homepage`, `license`, `architecture`, `bin`, `shortcuts`, `checkver`, `autoupdate`), 4-space indentation, SPDX `MIT`, explicit `architecture`, portable binaries, working `checkver`/`autoupdate`. Release asset must contain both executables and the hash must match the published zip.
4. Test install, shortcuts, CLI, uninstall, persistence; keep the PR to one manifest only.
5. PR title: `pcoffee: Add version 0.1.0`; add a `/verify` comment to trigger the automatic manifest verifier. Fix any verifier findings and address review.
6. Future releases are picked up by Excavator through `autoupdate`; version-bump-only PRs are not accepted.

## WinGet

Status: submitted in PR https://github.com/microsoft/winget-pkgs/pull/518743 on 2026-12-27; CLA signed and all validation checks (01–10) pass as of 2026-12-29, awaiting review and acceptance in `microsoft/winget-pkgs`. `winget install leni8ec.pcoffee` does not work yet, so the README intentionally omits WinGet installation until acceptance (tracked as blocked task D2 in [PLANS.md](../../PLANS.md)).

Prepared manifests: `winget/manifests/l/leni8ec/pcoffee/<version>/` (`version`, `locale.en-US`, `installer`), using manifest schema `1.28.0` and package identifier `leni8ec.pcoffee`; `0.1.0` is submitted in PR #518743 and `0.2.0` is prepared locally. The installer is a zip with nested portable executables (`pcoffee.exe` and `pc.exe`, command aliases `pcoffee` and `pc`).

### Local validation and testing

```powershell
winget validate --manifest winget\manifests\l\leni8ec\pcoffee\0.1.0
```

Local installation test requires elevation to enable local manifests:

```powershell
winget settings --enable LocalManifestFiles
winget install --manifest winget\manifests\l\leni8ec\pcoffee\0.1.0
```

For an isolated test use Windows Sandbox with `Tools\SandboxTest.ps1` from `microsoft/winget-pkgs`, or a disposable VM. Do not run power-state tests against the working host.

### Submission to microsoft/winget-pkgs

Sources: [winget-pkgs README](https://github.com/microsoft/winget-pkgs), [Authoring manifests](https://github.com/microsoft/winget-pkgs/blob/master/doc/Authoring.md), [First-time contributor checklist](https://github.com/microsoft/winget-pkgs/blob/master/doc/FirstContribution.md), [Policies](https://github.com/microsoft/winget-pkgs/blob/master/doc/Policies.md).

1. Publish the GitHub Release with `pcoffee.zip` and make sure the hash in the installer manifest matches it. Do not add WinGet submission to the release workflow before acceptance. After acceptance, complete D2 in [PLANS.md](../../PLANS.md): restore the `Install with winget` section in both READMEs and update `docs/build.md`, this note, and `.github/workflows/release.yml` to either automate the WinGet version-update PR (for example with `wingetcreate` and a token allowed to fork/open PRs in `microsoft/winget-pkgs`) or explicitly document the manual submission step for every future release. When automated, missing credentials or submission failures must fail the workflow visibly; do not skip silently.
2. Fork `microsoft/winget-pkgs`, create a branch, and copy the directory tree `winget/manifests/l/leni8ec/pcoffee/0.1.0/` into the fork at the identical path `manifests/l/leni8ec/pcoffee/0.1.0/`. Directory segments match the PackageIdentifier case-sensitively.
3. Keep the PR to manifest files only, one package version per PR. Routine manifest submissions do not need a separate issue first.
4. Open the PR with a descriptive title (for example `New package: leni8ec.pcoffee version 0.1.0`). The WinGet Validation Pipeline runs automatically on the PR; complete the Microsoft CLA bot request once if prompted.
5. WinGet does not automatically pick up new GitHub Releases; every new version needs a manifest update PR. Future versions can be updated manually with a new version directory or with `wingetcreate update leni8ec.pcoffee --version <version> --urls <zip-url>` (from `winget install wingetcreate`), then validated and submitted as a PR. After WinGet acceptance, wire this step into the release pipeline as described in step 1.
6. Installer policy: archive installers are allowed when the nested installer is a supported type; portable executables are supported in `zip` archives. Scripts (`.bat`/`.ps1`) are not valid installers.
