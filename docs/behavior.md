# Program behavior

User-visible semantics: timer rules, time syntax, command effects, conflict rules, and persisted preferences. Interface norms are in [style.md](style.md), icons in [icons.md](icons.md), architecture in [architecture.md](architecture.md).

## Timers

Up to three timers can exist at once, one per type, in order **hold**, **sleep**, **awake**:

- **hold** — keeps Windows awake from now until a chosen time (`hold 90`, `hold until 22:50`) or indefinitely (`hold`). `hold reset` cancels only the hold timer; `release` releases the hold and cancels all timers.
- **sleep** — suspends Windows at a chosen time (`sleep 60`, `sleep at 22:50`) or immediately (`sleep now`). `sleep reset` cancels the sleep timer. Uses S3 sleep.
- **awake** — wakes the PC from sleep at a chosen time (`awake 60`, `awake 22:50`) using a Windows wake timer. Requires administrator rights; without them menu items are disabled with `(require admin)` and the CLI prints `awake requires administrator rights: run pcoffee as admin.`. Works from S3/S4 sleep when Wake Timers are enabled in BIOS/OS; cannot wake from full shutdown (S5). `awake reset` removes the wake timer. Removing an armed wake timer also requires administrator rights: a non-admin `release` or tray click cancels hold and sleep timers but leaves the wake timer armed and visible in status; use `awake reset` from an elevated CLI.

## Time syntax

A plain integer is relative minutes (`60` = in 60 minutes). Any separator `.`, `-`, or `:` means an absolute clock time (`22.50`, `22-50`, `22:50`); if that time has already passed today, tomorrow is used. Explicit `at|after|until|for` prefixes are optional.

## Aliases

`st` = `status`, `on` = `hold`, `off` / `reset` = `release`.

## Overlap rules

A new timer of the same type replaces the previous one. A new timer also cancels any existing timer whose window overlaps it (new timer wins):

- setting **sleep** cancels **hold** if sleep is due before or at hold end, and cancels **awake** if that wake is earlier than sleep;
- setting **hold** cancels **sleep** if sleep is due before or at hold end, and cancels **awake** if that wake is not earlier than hold end;
- setting **awake** cancels **hold** if hold ends not later than the wake time, and cancels **sleep** if sleep is due at or after the wake time.

An indefinite hold is treated as having no end for these rules and is cancelled when sleep or awake is set. Example: `hold till 09:24` plus `sleep at 08:54` is a conflict; setting the sleep timer cancels the hold.

## Manual control

- Left-click on the tray icon: if any timer is active, all removable timers are cancelled and the state becomes off; otherwise it toggles the hold on/off. Right-click only opens the menu.
- Each timer group's `Reset` cancels only that group's timer.
- `release` / `off` / `reset` cancels all timers and releases the hold, subject to the wake-timer elevation limit above.
- When a timer fires, the state changes accordingly (sleep suspends, hold end releases the hold, wake time clears the elapsed wake marker) and the fired timer is cleared.

## Time picker interaction

- One dialog handles both relative duration ("In") and absolute clock time ("At"); the menu item preselects the mode, and a switch inside the dialog changes it. Switching preserves the intended moment: duration becomes the clock time now + duration, and clock time becomes the rounded duration until that moment.
- Direct entry in the Hours/Minutes fields selects the current value on focus; two typed hour digits move focus to minutes; Enter submits and Esc cancels.
- Values snap to the nearest 10 minutes. Clock times stay within one day and roll to tomorrow when the chosen time has already passed; relative durations clamp to 0..24 hours.
- The slider and `-10 min` / `+10 min` buttons step by 10 minutes. In relative mode the slider spans 0..24 hours. In clock mode it spans the next 24 hours starting from the next upcoming 10-minute mark: moving left moves the moment earlier and stops there instead of jumping to tomorrow, and stepping never escapes the window. Quick `30 min`, `1 hour`, `2 hours`, and `3 hours` presets appear in relative mode only.
- A live preview shows the resulting clock time and relative offset or duration on one line.
- Opening in clock mode starts at now + 1 hour rounded to the nearest 10 minutes. Opening in relative mode uses the remembered value if remembering is enabled, otherwise the default (90 min for hold, 60 min for sleep/awake).
- The "Remember last value" checkbox appears in relative mode and is checked by default; submitting a relative value with it checked stores that timer's duration, and unchecking it deletes the stored duration.

## Persistence

Language, icon theme, and remembered relative durations are stored per user in the application data directory. Missing or invalid stored values fall back to defaults (system language, color theme, enabled remembering).
