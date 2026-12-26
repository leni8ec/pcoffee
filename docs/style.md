# Interface and visual style

Normative presentation rules: ordering, layout, and localization conventions. Command semantics and timer rules are in [behavior.md](behavior.md); icon norms are in [icons.md](icons.md). Exact colors, dimensions, and control geometry live in source code; the user-visible strings live in `src/lang/*.json`.

## Ordering (everywhere)

**hold > sleep > awake** in CLI help, status lines, top-level tray menu groups, and icon dot slots.

## CLI presentation

- Help opens with the project caption from the language resources, then a single flat command list: one command per line, no section headers, no compound command lines, descriptions aligned in one column.
- Status is terse and parses cleanly in a terminal: an OFF state is one line; an ON state has an `ON` header, a blank line, then one aligned line per active timer. Times align in their own column.
- Tooltips repeat the state compactly and fit the Windows tray tooltip length limit.

## Tray menu layout

- First item: the tray toggle with the current state (`ON` / `OFF`), with no parenthetical hint, followed by a separator.
- Top-level timer groups appear in order `Hold`, `Sleep`, `Awake`. Submenu item labels stay lowercase (`at...`, `after...`, `until...`, `for...`); duration presets read like `for 30 min` / `after 30 min`.
- Each timer group starts with `Reset` (disabled when that group has no timer), then a separator, custom pickers, a separator, and presets.
- An active group gets a clock suffix on its top-level label (never a prefix, so the text does not shift).
- Below the groups: separator, display, theme, language, separator, Sleep now, Exit. Unavailable admin-only awake actions are disabled and marked where space allows.

## Time picker dialog

- One dark, compact dialog for both relative duration and absolute clock time, with a two-option mode switch at the top. Relative mode adds quick presets and the remember checkbox; clock mode hides them and stays shorter.
- Direct Hours/Minutes entry is the primary action, with a single-line live preview, a slider flanked by `-10 min` / `+10 min` buttons, and compact action buttons. Exact placement, sizing, and palette belong to the dialog implementation.
- Layout scales for the display DPI, keeps Russian labels unclipped, and supports keyboard-only use.

## Text and localization conventions

- The project rules in [AGENTS.md](../AGENTS.md) own language resource and documentation-language requirements; string keys and formatting live in `src/lang/*.json`.
- Visual assets and their provenance are covered in [icons.md](icons.md).
