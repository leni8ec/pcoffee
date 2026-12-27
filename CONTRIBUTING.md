# Contributing to pcoffee

Project rules live in [AGENTS.md](AGENTS.md); the documentation map is in [INDEX.md](INDEX.md). Build, install, and test commands are in [docs/build.md](docs/build.md).

## Workflow

- Follow [docs/behavior.md](docs/behavior.md), [docs/style.md](docs/style.md), [docs/icons.md](docs/icons.md), and [docs/architecture.md](docs/architecture.md). Keep documentation on intent, contracts, and observable behavior rather than implementation details.
- Run the test script after changing time parsing, timer rules, localization, or the picker.
- Use Conventional Commits for public changes: GitHub Release notes include `feat` entries first, then `fix`, then `perf`, newest first since the previous `v*` tag; other types and internal scopes (`docs`, `research`, `initiative`, `release`, `plans`, `ci`, `test`) are omitted. Put `Closes #123` / `Fixes #123` / `Resolves #123` in the commit body when a change closes an issue or PR; the reference is appended to the changelog entry.

## Before opening a PR

- The code compiles without warnings and the test script passes; GitHub Actions runs both on every PR via `.github/workflows/tests.yml`.
- `README.md` and `docs/` match the observable behavior; update [INDEX.md](INDEX.md) when adding or removing documents.
- `private/`, `docs/research/private/`, `bin/`, `.cache/`, local IP/MAC addresses, and keys are not committed.
