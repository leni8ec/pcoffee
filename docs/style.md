# Interface and visual style

Normative presentation rules: ordering, layout, and localization conventions. Command semantics and timer rules are in [behavior.md](behavior.md); icon norms are in [icons.md](icons.md). Exact colors, dimensions, and control geometry live in source code; the user-visible strings live in `src/lang/*.json`.

## Ordering (everywhere)

**hold > sleep > awake** in CLI help, status lines, top-level tray menu groups, and icon dot slots. The `Leases` tray submenu follows the `Awake` group before the display/theme section.

## CLI presentation

- Help opens with the project caption from the language resources and shows the full flat command list immediately: blocks separated by a blank line, one command per line, no section headers, no compound command lines, descriptions aligned in one column. Never invent category names that are not real commands. `pc help <command>` filters the lines matching an actual command (for example `pc help lease` or `pc help hold`). Help descriptions state the user-visible result, not output format or implementation details. Alternative tokens use `|` (`pc status | st`, `pc display hold | release`); `/` separates meanings in descriptions. The canonical command comes before its alias, and command naming follows the rule in [AGENTS.md](../AGENTS.md).
- Status is terse and parses cleanly in a terminal: an OFF state is one line; an ON state has an `ON` header, a blank line, then one aligned line per active timer and lease (`lease <id>` with an expiry time when the lease has a TTL). Times align in their own column.
- Tooltips repeat the state compactly and fit the Windows tray tooltip length limit.

## Tray menu layout

- First item: the tray toggle with the current state (`ON` / `OFF`), with no parenthetical hint, followed by a separator. While a program lease holds sleep the tray toggle never clears leases; when only leases hold sleep, turning off is locked (no-op) and the icon shows a lock badge.
- Top-level timer groups appear in hold > sleep > awake order and are localized (`Hold` / `Sleep` / `Awake` in English; `Не спать` / `Усыпить` / `Разбудить` in Russian). Submenu item labels stay lowercase; each group has one custom item `set...` (`настроить...`) opening the shared picker, and duration presets read like `for 30 min` / `after 30 min`.
- Each timer group starts with `Reset` (disabled when that group has no timer), then a separator, `set...`, a separator, and presets.
- An active group gets a clock suffix on its top-level label (never a prefix, so the text does not shift).
- Below the timer groups: the `Leases` submenu. It lists active leases and configured watched programs with `running` / `not running` state (or `No active leases`), followed by `Clear all` when watched programs are configured, a separator, `Watched programs...`, and the `Sleep after work: <prolong (<system sleep timeout>) / soon (5 s)>` toggle. The mode toggle changes its label in place and keeps the submenu open after a click. The watched-programs dialog lists entries with status, has `Clear all`, and opens a running-process picker to add an executable path; entries are removed individually. Both dialogs include a short hint that watched programs only detect process presence, not real activity; on first open they center on screen or parent, and both remember their last position.
- Below the groups: separator, `Display hold`, `Turn off display 🖥️`, separator, theme, language, separator, top-level `Autostart` checkbox, `Power options` submenu (Sleep now, separator, Hibernate, Shut down, Restart), `About (v<version>) ...` (muted dark coffee-gray, opens the repository homepage), Exit. Unavailable admin-only awake actions are disabled and marked where space allows.
- Power submenu items Sleep now executes immediately. Hibernate, Shut down, and Restart append a closed lock (`🔒`); the first click changes that item to an open lock (`🔓`) and keeps the submenu open, the second click executes it, and closing/reopening resets all locks to closed.

## Time picker dialog

- One dark, compact dialog for both relative duration and clock time; no mode switch, separate dialogs, or remember checkbox. The window title starts with ` ☕ ` (space, cup, space) and names the timer scope: ` ☕ Hold · Set time`, ` ☕ Sleep · Set time`, ` ☕ Awake · Set time` (` ☕ Не спать · Настроить время`, ` ☕ Сон · Настроить время`, ` ☕ Пробуждение · Настроить время`).
- Top row: `At` (`В`), a large clock-time field, and the day (`Today` / `Tomorrow`, `Сегодня` / `Завтра`) directly after the time. Below it, a centered caption shows only the relative duration in hours and minutes (`in 1 h 30 min` / `через 1 ч 30 мин`).
- Controls: a slider flanked by `-10 min` / `+10 min` buttons, then five evenly distributed quick presets (`30 min`, `1 hour`, `2 hours`, `3 hours`, `5 hours`), then a bordered hint card at the bottom with an info icon and two lines: `You can type a value:` followed by `22:50 — clock time · 25 or 365 — minutes` (localized). Buttons, the input field, and the hint card use soft rounded corners consistent with the countdown pill.
- Bottom row: a small rounded countdown pill at the left and compact rounded OK/Cancel buttons at the right. The pill fills on each quick-entry keystroke and drains over the 2-second input timeout; it stays empty while the input field is focused. The layout height stays stable. Exact placement, sizing, and palette belong to the dialog implementation.
- Layout scales for the display DPI, keeps Russian labels and hints unclipped, and supports keyboard-only use. Digits typed outside the input field always feed the duration entry.

## Text and localization conventions

- The project rules in [AGENTS.md](../AGENTS.md) own language resource and documentation-language requirements; string keys and formatting live in `src/lang/*.json`.
- Visual assets and their provenance are covered in [icons.md](icons.md).
