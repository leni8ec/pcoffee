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

- Dark, compact dialog for entering a custom absolute clock time or relative duration.
- Direct Hours/Minutes entry is the primary action, with a slider, `-10 min` / `+10 min` step buttons, quick relative presets, and a live preview of the resulting time or duration. Relative pickers include an optional remember checkbox; exact placement, sizing, and palette belong to the dialog implementation.
- Layout scales for the display DPI, keeps Russian labels unclipped, and supports keyboard-only use.

## Text and localization conventions

- All user-visible strings come from `src/lang/<code>.json`; no hardcoded UI strings in code. Each language file must contain the same keys, with `description` and `help` last.
- English is the default documentation and string language; Russian is provided. Documentation is written in English.
- Visual assets and their licenses are covered in [icons.md](icons.md).
