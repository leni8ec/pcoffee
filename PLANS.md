# Plans

Release checklists, the recurring release procedure, and a register of deferred work. Anything that cannot be completed now stays under "Deferred / blocked" with a stable ID, its blocker, and its resume condition; other documents link to that ID instead of keeping the task as a tail of a previous stage. When a blocker clears, move the work into its release section and remove the entry.

## Deferred / blocked

### D1 — Validate the Windows Sandbox harness end-to-end

- **State:** deferred (recorded 2026-12-29); blocked by the host environment.
- **Done:** `tests/sandbox/start-sandbox.ps1` and `tests/sandbox/sandbox-tests.ps1` are committed (`857dc52`) and described in [docs/research/testing-environments.md](docs/research/testing-environments.md); unit tests and CI pass.
- **Blocked by:** Windows Sandbox on the current host does not reach the guest desktop or logon command. Launches on 2026-12-27 left only `.wsb` files under `.cache/sandbox/`, with no guest log, `DONE`, or `result.json`. Host state, likely causes (Windows Sandbox `0.8.114.0` on Windows 11 26H2, GPU-PV/guest-session path), and the ordered recovery checklist are in `docs/research/private/sandbox/sandbox-diagnostics.md` (gitignored); recovery requires administrator rights.
- **Unblocks when:** Windows Sandbox starts to an interactive desktop on the host again, or another disposable Windows desktop environment is chosen from [docs/research/testing-environments.md](docs/research/testing-environments.md).
- **Resume:** run `powershell -NoProfile -ExecutionPolicy Bypass -File tests\sandbox\start-sandbox.ps1`; require a printed `failed=0`, `result.json`, and guest log; record the verified result in [testing-environments.md](docs/research/testing-environments.md) and remove D1.

### D2 — WinGet package acceptance and follow-up

- **State:** waiting on external review (checked 2026-12-29); cannot be completed locally.
- **Submitted:** PR https://github.com/microsoft/winget-pkgs/pull/518743 (package `leni8ec.pcoffee` 0.1.0); CLA signed; validation checks 01–10 pass; awaiting review and acceptance. The `0.2.0` manifests are prepared under `winget/manifests/l/leni8ec/pcoffee/0.2.0/` but are not submitted separately while the 0.1.0 PR is pending.
- **Constraint:** until accepted, `winget install leni8ec.pcoffee` does not work; keep the `Install with winget` sections out of `README.md`/`README.ru.md` and do not add WinGet submission to `.github/workflows/release.yml`.
- **Unblocks when:** the PR is merged into `microsoft/winget-pkgs`.
- **Resume:**
  1. Restore the `Install with winget` section in `README.md` and `README.ru.md`.
  2. Update `docs/build.md`, [docs/research/distribution.md](docs/research/distribution.md), and `.github/workflows/release.yml` so future releases submit the WinGet version-update PR automatically (for example with `wingetcreate`) or document the manual submission step explicitly. Automated submission must fail the workflow visibly on missing credentials or submission errors, never skip silently.
  3. Remove D2 and record the accepted package state.

### D3 — Scoop Extras submission

- **State:** deferred (checked 2026-12-29); blocked by package-request criteria and maintainer approval.
- **Blocked by:** Scoop Extras requires a reasonably well-known project (for GitHub, at least 100 stars and/or 50 forks) and an accepted package-request issue before a PR; `leni8ec/pcoffee` currently has 0 stars and 0 forks.
- **Unblocks when:** the repository meets the popularity threshold or maintainers accept an exception after an issue.
- **Resume:** open a package-request issue in `ScoopInstaller/Extras`, wait for approval, then follow [docs/research/distribution.md](docs/research/distribution.md#scoop-extras-submission) (fork, add `bucket/pcoffee.json` for the current release, open PR, comment `/verify`). A promotion plan is kept in gitignored `docs/research/private/promotion/`.

## Release procedure (recurring)

- Bump the version in `src/Program.cs`, `src/app.manifest`, `bucket/pcoffee.json`, and the WinGet manifests; push `main` and tag `v<version>`. Detailed checklist: [docs/research/distribution.md](docs/research/distribution.md#release-checklist-current-010).
- The release workflow builds, tests, packages, attests, and publishes `pcoffee.zip`; generates changelog notes from `feat`/`fix`/`perf` commits (features first, then fixes, then performance; newest first; closing `#123` references appended); and updates the Scoop and WinGet manifest hashes on `main`.
- WinGet does not auto-update from GitHub Releases: every release after D2 acceptance must also submit the updated manifest to `microsoft/winget-pkgs` through the updated release pipeline or a manual `wingetcreate` PR.
- After D3 acceptance, Excavator updates Scoop Extras automatically.

## Release 0.2.0 (published)

- [x] Version 0.2.0 in sources, manifest, Scoop and WinGet manifests.
- [x] Push `v0.2.0`; release workflow published `pcoffee.zip`, verified tests and metadata, generated changelog notes, attested provenance, and recorded the archive hash in Scoop and WinGet manifests on `main`.
- [x] Verify the GitHub Release asset, provenance (`gh attestation verify`), and manifest-hash commit.
- [x] `winget validate` on `winget/manifests/l/leni8ec/pcoffee/0.2.0`.

## Release 0.1.0 (published)

- [x] Version 0.1.0 in sources, manifest, Scoop and WinGet manifests.
- [x] Tag-triggered release workflow builds, tests, packages, publishes `pcoffee.zip` with SLSA build provenance, and records the archive hash in Scoop and WinGet manifests on `main`.
- [x] WinGet manifests validated with `winget validate`.
- [x] Tests, GitHub Actions workflows, README (EN/RU) and rounded dialog screenshot.
- [x] Publish repository `leni8ec/pcoffee` to GitHub and set About description + topics from [docs/research/keywords.md](docs/research/keywords.md).
- [x] Push tag `v0.1.0`; verify the GitHub Release asset, provenance (`gh attestation verify`), and manifest-hash commit.
- [x] Verify custom Scoop bucket install from the published release.
