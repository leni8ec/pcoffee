# Program behavior

User-visible semantics: timer rules, time syntax, command effects, conflict rules, and persisted preferences. Interface norms are in [style.md](style.md), icons in [icons.md](icons.md), architecture in [architecture.md](architecture.md).

## Timers

Up to three timers can exist at once, one per type, in order **hold**, **sleep**, **awake**:

- **hold** — keeps Windows awake from now until a chosen time (`hold 90`, `hold until 22:50`) or indefinitely (`hold`). `hold reset` cancels only the hold timer; `release` releases the hold, cancels all timers, and clears all leases.
- **sleep** — suspends Windows at a chosen time (`sleep 60`, `sleep at 22:50`) or immediately (`sleep` / `sleep now`; `sleep` is an alias for `sleep now`). `sleep reset` cancels the sleep timer. Uses S3 sleep.
- **awake** — wakes the PC from sleep at a chosen time (`awake 60`, `awake 22:50`) using a Windows wake timer. Requires administrator rights; without them menu items are disabled with `(require admin)` and the CLI prints `awake requires administrator rights: run pcoffee as admin.`. Works from S3/S4 sleep when Wake Timers are enabled in BIOS/OS; cannot wake from full shutdown (S5). `awake reset` removes the wake timer. Removing an armed wake timer also requires administrator rights: a non-admin `release` or tray click cancels hold and sleep timers but leaves the wake timer armed and visible in status; use `awake reset` from an elevated CLI.

## Time syntax

A plain integer is relative minutes (`60` = in 60 minutes). Any separator `.`, `-`, `:`, or `,` means an absolute clock time (`22.50`, `22-50`, `22:50`, `22,50`); if that time has already passed today, tomorrow is used. Explicit `at|after|until|for` prefixes are optional.

## Command aliases

`pc status | st`: the canonical command is `pc status`, with `st` as its short alias. `pc sleep` without arguments is shorthand for `pc sleep now`. There are no `on`, `off`, or bare `reset` aliases; use `hold` and `release` explicitly.

## Overlap rules

A new timer of the same type replaces the previous one. A new timer also cancels any existing timer whose window overlaps it (new timer wins):

- setting **sleep** cancels **hold** if sleep is due before or at hold end, and cancels **awake** if that wake is earlier than sleep;
- setting **hold** cancels **sleep** if sleep is due before or at hold end, and cancels **awake** if that wake is not earlier than hold end;
- setting **awake** cancels **hold** if hold ends not later than the wake time, and cancels **sleep** if sleep is due at or after the wake time.

An indefinite hold is treated as having no end for these rules and is cancelled when sleep or awake is set. Example: `hold till 09:24` plus `sleep at 08:54` is a conflict; setting the sleep timer cancels the hold.

## Manual control

- Left-click on the tray icon and the top toggle item control only the manual hold and local timers. If a manual hold or local timer is active, they release the hold and cancel removable timers without touching program leases. When a program lease holds sleep and no manual hold/local timer is active, turning off is locked: clicking does nothing and the icon shows a lock badge. Otherwise the click turns the manual hold on. Right-click only opens the menu.
- Each timer group's `Reset` cancels only that group's timer; cancelling the hold group does not release active leases.
- `release` cancels all timers, releases the hold and clears all leases (explicit override from the CLI), subject to the wake-timer elevation limit above.
- When a timer fires, the state changes accordingly (sleep suspends, hold end releases the hold, wake time clears the elapsed wake marker) and the fired timer is cleared.
- Display and power commands: `display hold` keeps the display on; `display release` allows display sleep; `display off` turns the display off immediately (mouse movement or a key press wakes it) and works from the CLI or tray menu. The tray's `Power options` submenu contains Sleep now (S3), a separator, Hibernate, Shut down, and Restart. Sleep now executes immediately. Hibernate, Shut down, and Restart show a closed lock; the first click arms the item and shows an open lock while keeping the submenu open, and the second click executes it. Reopening the menu resets the locks to closed. Their CLI equivalents are `sleep`/`sleep now`, `hibernate`, `shutdown`, and `restart`.
- Autostart: `pc tray autostart add` writes the current user's `Run` registry value `pcoffee` pointing to `"pcoffee.exe" --tray`, and `pc tray autostart remove` deletes it. The same toggle is the top-level `Autostart` menu item above `Power options`. It needs no elevation and works without the tray running.
- About: the tray menu item `About (v<version>) ...` sits above `Exit`, uses a muted dark coffee-gray text color, and opens `https://github.com/leni8ec/pcoffee` in the default browser.

## Sleep-hold leases

Programs can hold sleep separately from the manual tray toggle through per-program leases. The PC stays awake while the manual hold (including a timed hold) is on **or** at least one lease is active. Each lease has an `id`, an optional `ttl` in seconds, and an optional `reason`; repeating `hold` with the same `id` refreshes its TTL (omitted or `0` means no expiry, held until released, cleared by explicit `pc release`, or tray exit).

- **Control endpoint protocol**: JSON lines with `"v":1` over the existing named pipe, one request per connection:
  ```json
  {"v":1,"cmd":"hold","id":"opencode","ttl":300,"reason":"agent run"}
  {"v":1,"cmd":"release","id":"opencode"}
  {"v":1,"cmd":"status"}
  ```
  Replies are single-line JSON. `hold` returns `ok`, `id`, `ttl`, `expiresIn`; `release` returns `ok`, `id`, `released` and is idempotent for absent or expired IDs; `status` returns `manual`, `combined`, and a `leases` array with `id`, `ttl`, `expiresIn`, `reason`, `source` (`explicit` or `watched`). Errors return `{"v":1,"ok":false,"error":"..."}`. IDs are non-empty, at most 128 characters, without control characters; TTL is whole seconds `0..31536000`.
- **CLI**: `pc lease hold <id> [ttl]` acquires or refreshes a named lease; `pc lease release <id>` removes only that lease; `pc lease status` shows manual state, active leases, and the combined verdict; `pc lease run [--id <id>] [--ttl <sec>] -- <command> [args...]` runs a command under a lease (`run:<child-pid>` by default, default TTL 300 seconds, renewed at half the TTL, released on exit, propagates the child exit code); `pc lease mode prolong|soon` selects the sleep-timer behaviour after leases end.
- **Manual override and lock**: `pc release` clears all leases together with the manual hold and timers. The tray toggle and left-click never clear leases; while any lease is active the icon carries a lock badge, and turning off is a no-op when only leases hold sleep. `pc hold reset` affects only the manual hold timer. Releasing one lease leaves other leases and the manual hold untouched.
- **Watched programs**: the tray menu `Leases` submenu lists active leases and configured watched programs with `running` / `not running` state, and `Clear all` removes every watched program (the dialog has the same action). `Watched programs...` opens a dialog to add entries from a running-process picker or remove them; the hint in both dialogs explains that this mode tracks process presence only, not whether the program is actually working. Matching uses the exact full executable path (case-insensitive) across running PIDs; a watched program that is running contributes the synthetic lease `watch:<full path>`. The tray checks watched programs once a minute. Processes whose executable path is not readable (elevated or protected) are not listed or matched. Both dialogs center on screen/parent on first open and remember their last position per user.
- **Sleep-timer interaction**: an armed sleep timer that becomes due while any lease is active does not suspend and stays armed; the deferral does not cancel the lease or the user's sleep intent. When the last lease ends while the timer is deferred, `prolong` mode (default) extends sleep by the Windows `Sleep after` timeout from the active power plan for the current power source (read from the system; falls back to the other power rail or 30 minutes when never/unavailable), while `soon` mode fires after 5 seconds. The mode is chosen with `pc lease mode` or the `Leases` submenu; the submenu stays open when toggled, and the `prolong (<time>)` label shows the system timeout in minutes or hours (e.g. `prolong (1 h)`). Immediate `sleep now` and other explicit power actions are not deferred by leases.
- **Persistence**: the sleep-after-work mode is stored as `leasesleepmode` in `settings.txt` (`prolong`/`soon`; legacy `countdown`/`restart`/`fresh`/`grace` values normalize on load); watched programs are stored as `watched.0`, `watched.1`, ... in `settings.txt`, and invalid paths are dropped on load; dialog positions use `watched_x`, `watched_y`, `picker_x`, `picker_y`.

## Time picker interaction

- Each timer group has one `set...` (`настроить...`) item that opens the same compact dialog; there are no separate dialogs or mode switches. The dialog always shows both representations of the same moment:
  - the input field, normally showing the concrete target time in 24-hour `HH:mm`;
  - the day (`Today` / `Tomorrow`, `Сегодня` / `Завтра`) directly after the time field;
  - a caption under it with only the relative duration in hours and minutes (`in 1 h 30 min`);
  - a slider, `-10 min` / `+10 min` buttons, and `30 min` / `1 hour` / `2 hours` / `3 hours` / `5 hours` presets that adjust that duration; the time field updates to match.
- The input field accepts both formats with the same contract as the CLI: plain digits are relative minutes (`25` = 25 minutes, `365` = 6 h 5 min, shown in hours in the caption), while a value with a separator is clock time (`22:50`). Dot, comma, dash, and colon are all accepted as separators; `.`, `,`, and `-` are converted to `:` immediately while typing. The field is limited to 5 characters; invalid or incomplete input disables OK and shows a short error hint.
- Clock input preserves the exact minute, requires hours 00..23 and minutes 00..59, and rolls a passed time to tomorrow. Typing a separator on an empty field starts from `0:`; a repeated separator is ignored instead of creating a second colon (for example `0..2` becomes `0:2`, normalized to `00:02` on commit). Leaving the field normalizes any valid value to `HH:mm` without changing whether it was entered as relative minutes or clock time.
- Typing anywhere outside the input field feeds a single timed quick entry with the same grammar as the field: digits are relative minutes (`25` = 25 minutes, `365` = 6 h 5 min, limited to 4 digits and 1..1440), while a separator switches the same entry to clock time (`22.50`, `22,50`, `22-50`, or `22:50` complete as `22:50`) and keeps the input field unfocused. Separators typed outside the field are converted to `:` in the quick entry too. Clock and duration stay synchronized in both directions, and Backspace edits the quick entry.
- Quick entry outside the field resets after 2 seconds without typing, or after the dialog loses focus or another control is used: the next digit starts a new entry instead of appending. A small rounded pill indicator at the bottom-left beside the action buttons fills on each keystroke and drains over those 2 seconds; an incomplete or invalid quick entry restores the previous valid value when it expires, while a valid one is kept. Clicking anywhere outside the input field drops its focus (and normalizes a valid value), returning to timed quick entry; while the input field is focused, the timeout does not run and the indicator is empty.
- A bordered hint card at the bottom explains the two input forms with examples: `You can type a value: 22:50 — clock time · 25 or 365 — minutes` (localized).
- Enter submits a valid value; Esc cancels.
- The dialog opens with the remembered relative duration (or the default: 90 min for hold, 60 min for sleep/awake) already shown as both duration and clock time.
- Relative durations are remembered automatically per timer when submitted from relative input (typed minutes, slider, presets, or ±10); the next opening restores that duration. A value set only as clock time leaves the remembered relative duration unchanged.

## Persistence

Language, icon theme, remembered relative durations, the lease sleep-after-work mode, watched programs, and watched/picker dialog positions are stored per user in the application data directory. Remembering is automatic per timer, with no checkbox. Missing or invalid stored values fall back to defaults (system language, color theme, default durations, `prolong` mode, no watched programs).

## System footprint

Everything the utility can leave behind is named with `pcoffee` or lives under the `pcoffee` folder:

- `%LOCALAPPDATA%\pcoffee\settings.txt` — user preferences, remembered durations, lease mode, watched program paths, and dialog positions.
- Scheduled task `pcoffee-awake` — exists only while an awake timer is armed; remove with `pc awake reset` or `pc purge` (elevated).
- Registry value `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\pcoffee` — exists only while autostart is enabled; remove with `pc tray autostart remove` or `pc purge`.
- Control pipe `Local\Pcoffee_<SID>` — exists only while the tray is running.
- Temporary `wake-task.xml` inside the `pcoffee` folder — removed after scheduling.

To remove all traces in one step, run `pc purge` (elevated if a wake timer was armed): it stops the tray, clears the `pcoffee-awake` task, removes the autostart entry and deletes `%LOCALAPPDATA%\pcoffee`. It does not delete the executables themselves; use `scoop uninstall pcoffee` for a Scoop install or delete the unpacked folder.
