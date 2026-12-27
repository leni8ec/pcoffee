# Search keywords and discovery

How people find tools like pcoffee. Evidence collected 2026-12-27 with GitHub repository search API queries (`gh api search/repositories`) and top matching repository descriptions/topics.

## Keyword clusters

| Cluster | What users search / write | Evidence from matching repositories |
|---|---|---|
| Core problem | keep windows awake, keep pc awake, keep computer awake, prevent windows sleep, prevent sleep windows, stop windows from sleeping, stay awake, no sleep windows | Wakelock, jiggler, stay-awake, Insomnia, NoSleep, SleepPreventer, Caffeine ports |
| Brand alternatives | caffeine alternative, caffeine for windows, caffeine windows alternative, PowerToys Awake alternative, NoSleep alternative, Insomnia/Amphetamine alternative | CaffeinePP, wincaffeine, stay-awake-widget ("Caffeine alternative"), Sahran ("Caffeine/Insomnia alternative"), caffeinate-tray ("PowerToys Awake alternative") |
| Tray and simplicity | windows tray keep awake, system tray keep awake, portable keep awake, one click no sleep, no admin | mate, WinAwake, KeepAwakeTray, StayAwake, BrewKeep |
| Timers | windows sleep timer, sleep timer tray, shutdown timer, schedule sleep, wake timer | MoriaS, SleepTimer, windows-shutdown-timer, PowerTimer |
| Remote and power | wake on lan, wakeonlan, magic packet, remote wake windows, sleep on lan, ssh windows sleep, remote shutdown | WakeOnLAN, wol, sleep-on-lan, Remote-Wake-Sleep-On-LAN-Server |
| AI agents (emerging) | keep awake while AI agents run, keep PC awake while Claude Code / Codex / OpenCode runs, prevent sleep while coding agents work | macOS-oriented Insomnia, adrafinil, Amphetamine, StayAwake, snoozy; a Windows SleepLess tool with "while Claude Code runs" mode. Strong macOS coverage, little unified Windows coverage |
| Developer/API | SetThreadExecutionState, ES_SYSTEM_REQUIRED, keep awake CLI, prevent sleep script | Caffeine-for-Windows, keep-awake, NoSleep source descriptions |

Russian-language queries are largely the same concepts: «не дать компьютеру уснуть», «запретить сон Windows», «таймер сна Windows», «будильник Windows», «Wake-on-LAN», «управление компьютером по SSH».

## Recommendations for pcoffee

- Keep the README first paragraph natural and explicit: "keep awake", "prevent Windows from sleeping", "Caffeine alternative", "PowerToys Awake alternative", "sleep and wake timers", "SSH", "Wake-on-LAN".
- Keep the comparison table: users search competitor names ("Caffeine", "PowerToys Awake", "NoSleep", "keep-awake") and alternatives.
- GitHub About description (short): `Keep Windows awake while AI agents work — tray utility with SSH CLI, sleep/wake timers and Wake-on-LAN.`
- GitHub topics to set after creating the repository: `windows`, `windows-11`, `tray`, `keep-awake`, `prevent-sleep`, `sleep`, `caffeine`, `powertoys-awake`, `wake-on-lan`, `ssh`, `cli`, `ai-agents`, `portable`.
- Do not stuff keywords into prose; the README table and one keyword-rich paragraph are enough. Winget/Scoop descriptions already use the same terms.
- The AI-agent angle is a differentiator: existing "keep awake while Claude Code/Codex runs" tools are mostly macOS-only, while pcoffee combines tray, CLI over SSH, timers and Wake-on-LAN on Windows.
