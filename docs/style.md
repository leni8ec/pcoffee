# Interface and visual style

Normative rules for presentation: ordering, captions, formatting, menu layout, dialog layout, and localization conventions. Command semantics and timer rules are in [behavior.md](behavior.md); icon geometry is in [icons.md](icons.md); implementation is in [architecture.md](architecture.md).

## Ordering (everywhere)

**hold > sleep > awake** in CLI help, status lines, top-level tray menu groups, and icon dot slots.

## CLI presentation

- Caption (first line of help, leading space, no space after the cup, blank line after):
  ` pcoffee ☕Keeps device awake while your AI agents work. Drink coffee! ☕`
- Help is a **single flat list**, one command per line, no section headers, no compound lines like `pc install | exit | help`. Description column starts at character 34 (2-space indent + command padded to 32).
- Status format:
  ```

   pcoffee ☕OFF (normal sleep)
  ```
  Off: leading blank line and a single line.

  ```

   pcoffee ☕ON

    hold till       09:29
    sleep at        22:50
  ```
  On: leading blank line, `ON` header, blank line, then one line per active timer with 2 leading spaces and labels padded to 16 characters so all times start in the same column. Tooltip format is separate and compact.
- Tooltips are compact to respect the 63-character `NotifyIcon.Text` limit.

## Tray menu layout

- First item: `pcoffee ☕ ON` / `pcoffee ☕ OFF`, with **no** parenthetical hint, followed by a separator.
- Top-level group labels are capitalized: `Hold`, `Sleep`, `Awake`. Submenu item labels stay lowercase: `at...`, `after...`, `until...`, `for...`; presets use `for 30 min`, `after 30 min`, etc.
- Each group: `Reset` first (disabled when that group has no timer), separator, custom pickers, separator, presets.
- When a group's timer is active, its top-level label gets a `🕒` **suffix** (never a prefix, so text does not shift).
- Below the groups: separator, display, theme, language, separator, Sleep now, Exit.
- Icon themes, dot indicators, and the `🕒` group mark: [icons.md](icons.md) and the rules above.

## Time picker dialog

- Dark palette: background `#202020`, text `#F0F0F0`, muted text `#B8B8B8`, input `#303030`, preview card `#2A2A2A` with border `#3E3E3E`, OK accent `#A97145` (hover `#B87D50`, pressed `#8E5D3A`), Cancel `#373737` (hover `#424242`, pressed `#262626`).
- Logical width 360 px with dynamic height (~242–312 px depending on the relative presets and remember checkbox); 24 px side margins; layout dimensions scale once from the screen DPI.
- Large centered Hours/Minutes fields (132 px wide, 18 pt bold), a two-line preview card, a slider with hidden ticks flanked by `-10 min` / `+10 min` buttons, relative preset chips, optional remember checkbox, and right-aligned OK/Cancel buttons.
- Slider: 10-minute steps; relative range 0..144 (24 hours); absolute range 0..143 (00:00..23:50).
- Dialog interaction rules (auto-advance, rounding, preview, remember checkbox) are part of behavior in [behavior.md](behavior.md).

## Text and localization conventions

- All UI strings live in `src/lang/<code>.json` embedded as resources; `description` and `help` are the last two keys, with `help` last.
- English is the default documentation and string language; Russian is provided. Documentation is written in English.
- Visual assets and their licenses are covered in [icons.md](icons.md).
