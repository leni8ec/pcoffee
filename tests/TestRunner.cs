using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Pcoffee.Tests
{
    internal static class TestRunner
    {
        private static int failures;
        private static int passes;

        private static void Check(string name, bool condition)
        {
            if (condition)
            {
                passes++;
                Console.WriteLine("PASS " + name);
            }
            else
            {
                failures++;
                Console.WriteLine("FAIL " + name);
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            RunTimeSpecTests();
            RunTimerRuleTests();
            RunLeaseTests();
            RunLeaseSleepRuleTests();
            RunWatchedProgramTests();
            RunLeasesMenuTests();
            RunHelpTopicTests();
            RunTrayToggleAndIconTests();
            RunLocalizationTests();
            RunAutostartTests();
            RunPowerConfirmTests();
            RunPickerTests();
            Console.WriteLine();
            Console.WriteLine("Passed: " + passes + ", failed: " + failures);
            return failures == 0 ? 0 : 1;
        }

        private static void RunTimeSpecTests()
        {
            DateTime now = new DateTime(2026, 12, 26, 10, 0, 30);
            bool absolute;
            int minutes;
            DateTime clock;

            Check("time: relative minutes",
                TimeSpec.TryParse("90", now, out absolute, out minutes, out clock) &&
                !absolute && minutes == 90 && clock == DateTime.MinValue);
            Check("time: colon clock stays absolute",
                TimeSpec.TryParse("22:50", now, out absolute, out minutes, out clock) &&
                absolute && clock == new DateTime(2026, 12, 26, 22, 50, 0));
            Check("time: dot clock",
                TimeSpec.TryParse("22.50", now, out absolute, out minutes, out clock) &&
                absolute && clock == new DateTime(2026, 12, 26, 22, 50, 0));
            Check("time: dash clock",
                TimeSpec.TryParse("22-50", now, out absolute, out minutes, out clock) &&
                absolute && clock == new DateTime(2026, 12, 26, 22, 50, 0));
            Check("time: comma clock",
                TimeSpec.TryParse("22,50", now, out absolute, out minutes, out clock) &&
                absolute && clock == new DateTime(2026, 12, 26, 22, 50, 0));
            Check("time: passed clock rolls to tomorrow",
                TimeSpec.TryParse("09:15", now, out absolute, out minutes, out clock) &&
                absolute && clock == new DateTime(2026, 12, 27, 9, 15, 0));
            Check("time: equal clock rolls to tomorrow",
                TimeSpec.TryParse("10:00", now, out absolute, out minutes, out clock) &&
                absolute && clock == new DateTime(2026, 12, 27, 10, 0, 0));
            Check("time: prefixed until",
                TimeSpec.TryParsePrefixed("until:22:50", now, out absolute, out minutes, out clock) &&
                absolute && clock == new DateTime(2026, 12, 26, 22, 50, 0));
            Check("time: prefixed after",
                TimeSpec.TryParsePrefixed("after:60", now, out absolute, out minutes, out clock) &&
                !absolute && minutes == 60);
            Check("time: prefixed for",
                TimeSpec.TryParsePrefixed("for:90", now, out absolute, out minutes, out clock) &&
                !absolute && minutes == 90);
            Check("time: prefixed at",
                TimeSpec.TryParsePrefixed("at:22.50", now, out absolute, out minutes, out clock) &&
                absolute && clock == new DateTime(2026, 12, 26, 22, 50, 0));

            string[] invalid = { "", " ", "0", "-5", "24:00", "22:60", "abc", "22:50:10", "1.2.3" };
            foreach (string value in invalid)
            {
                Check("time: rejects '" + value + "'",
                    !TimeSpec.TryParse(value, now, out absolute, out minutes, out clock));
            }
            Check("time: truncates seconds",
                TimeSpec.TruncateToMinute(new DateTime(2026, 12, 26, 10, 7, 35, 900)) ==
                new DateTime(2026, 12, 26, 10, 7, 0));
        }

        private static void RunTimerRuleTests()
        {
            DateTime empty = DateTime.MinValue;
            DateTime t10 = new DateTime(2026, 12, 26, 10, 0, 0);
            DateTime t11 = new DateTime(2026, 12, 26, 11, 0, 0);
            DateTime t12 = new DateTime(2026, 12, 26, 12, 0, 0);

            Check("rules: inactive timer",
                !TimerRules.IsActive(empty) && !TimerRules.IsDue(empty, t10));
            Check("rules: due at boundary",
                TimerRules.IsDue(t10, t10) && TimerRules.IsDue(t10, t11) && !TimerRules.IsDue(t12, t10));

            // Documented conflict example: hold till 09:24 + sleep at 08:54.
            DateTime hold924 = new DateTime(2026, 12, 26, 9, 24, 0);
            DateTime sleep854 = new DateTime(2026, 12, 26, 8, 54, 0);
            Check("rules: hold before sleep conflict",
                !TimerRules.KeepSleepAfterHold(sleep854, hold924) &&
                !TimerRules.KeepHoldAfterSleep(hold924, sleep854));
            Check("rules: sleep after hold end stays",
                TimerRules.KeepSleepAfterHold(t11, t10) &&
                TimerRules.KeepHoldAfterSleep(t10, t11));
            Check("rules: equal hold and sleep conflict",
                !TimerRules.KeepSleepAfterHold(t10, t10) &&
                !TimerRules.KeepHoldAfterSleep(t10, t10));
            Check("rules: hold cancels wake at or after hold end",
                !TimerRules.KeepWakeAfterHold(t11, t10) &&
                !TimerRules.KeepWakeAfterHold(t10, t10) &&
                TimerRules.KeepWakeAfterHold(t10, t11));
            Check("rules: wake cancels hold ending at or before wake",
                !TimerRules.KeepHoldAfterWake(t10, t11) &&
                !TimerRules.KeepHoldAfterWake(t10, t10) &&
                TimerRules.KeepHoldAfterWake(t11, t10));
            Check("rules: sleep before wake coexist",
                TimerRules.KeepWakeAfterSleep(t12, t11) &&
                TimerRules.KeepSleepAfterWake(t11, t12));
            Check("rules: wake before sleep cancels sleep",
                !TimerRules.KeepWakeAfterSleep(t11, t12) &&
                !TimerRules.KeepSleepAfterWake(t12, t11));
            Check("rules: equal sleep and wake boundary",
                TimerRules.KeepWakeAfterSleep(t11, t11) &&
                !TimerRules.KeepSleepAfterWake(t11, t11));
            Check("rules: absent timers stay absent",
                TimerRules.KeepSleepAfterHold(empty, t10) &&
                TimerRules.KeepWakeAfterHold(empty, t10) &&
                TimerRules.KeepWakeAfterSleep(empty, t10) &&
                TimerRules.KeepSleepAfterWake(empty, t10) &&
                !TimerRules.KeepHoldAfterSleep(empty, t10) &&
                !TimerRules.KeepHoldAfterWake(empty, t10));
        }

        private static void RunLeasesMenuTests()
        {
            Loc.Lang = "en";
            var context = (TrayContext)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(
                typeof(TrayContext));
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(TrayContext).GetField("_isAdmin", flags).SetValue(context, false);
            typeof(TrayContext).GetField("_leases", flags).SetValue(context, new LeaseRegistry());
            typeof(TrayContext).GetField("_watchedPaths", flags).SetValue(context,
                new List<string> { @"C:\Temp\Tools\Worker.exe" });

            var menu = new ContextMenuStrip();
            try
            {
                typeof(TrayContext).GetMethod("BuildMenu", flags).Invoke(context, new object[] { menu });
                var leasesGroup = (ToolStripMenuItem)typeof(TrayContext)
                    .GetField("_groupLeases", flags).GetValue(context);
                Check("leases menu: submenu is populated and can open",
                    leasesGroup != null && leasesGroup.HasDropDown && leasesGroup.DropDownItems.Count > 0);
                bool hasWatched = false;
                bool hasClearAll = false;
                bool hasMode = false;
                if (leasesGroup != null)
                {
                    foreach (ToolStripItem item in leasesGroup.DropDownItems)
                    {
                        if (item.Text == Loc.T("watchedPrograms")) hasWatched = true;
                        if (item.Text == Loc.T("watchedClearAll")) hasClearAll = true;
                        if ((item.Tag as string) == "leaseMode") hasMode = item.Text.Contains("prolong (");
                    }
                }
                Check("leases menu: includes watched programs, Clear all and prolong time label",
                    hasWatched && hasClearAll && hasMode);
                var closing = new ToolStripDropDownClosingEventArgs(ToolStripDropDownCloseReason.ItemClicked);
                typeof(TrayContext).GetField("_suppressLeasesClose", flags).SetValue(context, true);
                typeof(TrayContext).GetMethod("OnLeasesMenuClosing", flags).Invoke(context, new object[] { null, closing });
                Check("leases menu: mode click keeps the menu open",
                    closing.Cancel && !(bool)typeof(TrayContext).GetField("_suppressLeasesClose", flags).GetValue(context));
            }
            finally
            {
                menu.Dispose();
            }
        }

        private static void RunHelpTopicTests()
        {
            Loc.Lang = "en";
            string full = Program.HelpText(new[] { "help" });
            string hold = Program.HelpText(new[] { "help", "hold" });
            string lease = Program.HelpText(new[] { "help", "lease" });
            Check("help: default shows the full flat command list",
                full != null && full.Contains("pc tray start | exit") &&
                full.Contains("pc tray autostart add | remove") &&
                full.Contains("pc status | st") && full.Contains("pc hold reset") &&
                full.Contains("pc lease mode prolong | soon") && full.Contains("pc display off") &&
                full.Contains("pc wake <MAC|IP>") && full.Contains("pc purge") &&
                full.Contains("pc -v | --version") &&
                !full.Contains("More:") && !full.Contains("pc help timers"));
            Check("help: command lookup filters matching lines",
                hold != null && hold.Contains("pc hold reset") && !hold.Contains("pc sleep 60") &&
                lease != null && lease.Contains("pc lease status") &&
                lease.Contains("pc lease mode prolong | soon"));
            Check("help: unknown command returns null",
                Program.HelpText(new[] { "help", "nope" }) == null);
        }

        private static void RunTrayToggleAndIconTests()
        {
            Loc.Lang = "en";
            Check("tray toggle: active program lease blocks turning off",
                TrayToggle.Decide(false, false, true) == TrayToggleAction.LockedNoOp);
            Check("tray toggle: local hold or timers are released without clearing leases",
                TrayToggle.Decide(true, false, true) == TrayToggleAction.ReleaseLocal &&
                TrayToggle.Decide(false, true, true) == TrayToggleAction.ReleaseLocal);
            Check("tray toggle: idle state turns manual hold on",
                TrayToggle.Decide(false, false, false) == TrayToggleAction.TurnOnManual);
            using (Icon unlocked = Icons.Make("color", true, new[] { false, false, false }, false))
            using (Icon lockedColor = Icons.Make("color", true, new[] { false, false, false }, true))
            using (Icon lockedMono = Icons.Make("mono", true, new[] { false, false, false }, true))
                Check("icons: lock badge renders in color and mono themes",
                    unlocked != null && lockedColor != null && lockedMono != null);
            Check("sleep timeout: formats durations for the prolong label",
                SystemSleepTimeout.FormatSeconds(5) == "5 s" &&
                SystemSleepTimeout.FormatSeconds(1800) == "30 min" &&
                SystemSleepTimeout.FormatSeconds(3600) == "1 h" &&
                SystemSleepTimeout.FormatSeconds(5400) == "1 h 30 min" &&
                SystemSleepTimeout.ReadSeconds() > 0);
        }

        private static void RunLocalizationTests()
        {
            Loc.Lang = "ru";
            Check("loc: help lists the full command set in blocks",
                Loc.T("help").Contains("pc tray start | exit") &&
                Loc.T("help").Contains("pc tray autostart add | remove") &&
                Loc.T("help").Contains("pc status | st") &&
                Loc.T("help").Contains("pc hold reset") &&
                Loc.T("help").Contains("pc lease hold <id> [ttl]") &&
                Loc.T("help").Contains("pc lease mode prolong | soon") &&
                Loc.T("help").Contains("pc display off") &&
                Loc.T("help").Contains("pc purge") &&
                Loc.T("help").Contains("pc -v | --version") &&
                !Loc.T("help").Contains("pc help timers"));
            string fullHelp = Loc.T("help");
            Check("loc: help shows lease commands as a separate block",
                fullHelp.Contains("\n\n  pc lease hold <id> [ttl]") &&
                fullHelp.Contains("pc lease mode prolong | soon") &&
                fullHelp.Contains("\n\n  pc display hold | release") &&
                fullHelp.IndexOf("pc lease status", StringComparison.Ordinal) <
                fullHelp.IndexOf("\n\n  pc display hold | release", StringComparison.Ordinal));
            Check("loc: ru ok", Loc.T("ok") == "ОК");
            Check("loc: ru day and duration",
                Loc.T("today") == "Сегодня" && Loc.T("previewIn", Loc.T("durHM", 1, 30)) == "через 1 ч 30 мин");
            Check("loc: ru menu labels translated",
                Loc.T("groupHold") == "Не спать" && Loc.T("groupSleep") == "Усыпить" &&
                Loc.T("groupAwake") == "Разбудить" && Loc.T("when") == "настроить...");
            Check("loc: ru picker titles name the timer with cup mark",
                Loc.T("pickerTitleHold") == " ☕ Не спать · Настроить время" &&
                Loc.T("pickerTitleSleep") == " ☕ Сон · Настроить время" &&
                Loc.T("pickerTitleAwake") == " ☕ Пробуждение · Настроить время");
            Check("loc: help blocks list every command group",
                Loc.T("help").Contains("pc sleep now") &&
                Loc.T("help").Contains("pc awake reset") &&
                Loc.T("help").Contains("pc display hold | release") &&
                Loc.T("help").Contains("pc display off") &&
                Loc.T("help").Contains("pc sleep | hibernate") &&
                Loc.T("help").Contains("pc shutdown | restart") &&
                Loc.T("help").Contains("pc wake") &&
                Loc.T("help").Contains("pc purge") &&
                Loc.T("help").Contains("pc -v | --version") &&
                Loc.T("help").Contains("pc help [command]") &&
                Loc.T("purged").Length > 0);
            Check("loc: help lists tray commands first",
                Loc.T("help").IndexOf("pc tray start | exit") >= 0 &&
                Loc.T("help").IndexOf("pc tray start | exit") <
                Loc.T("help").IndexOf("pc tray autostart add | remove") &&
                Loc.T("help").IndexOf("pc tray autostart add | remove") <
                Loc.T("help").IndexOf("pc hold"));
            Check("version: cup mark and pcoffee X.Y.Z",
                System.Text.RegularExpressions.Regex.IsMatch(Program.VersionText(), @"^ ☕pcoffee \d+\.\d+\.\d+$"));
            Check("loc: about label uses app version (ru)",
                Loc.T("about", Program.VersionNumber()) == "О программе (v" + Program.VersionNumber() + ") ...");
            Check("loc: ru duration", Loc.T("durHM", 1, 30) == "1 ч 30 мин");
            Loc.Lang = "en";
            Check("loc: en ok", Loc.T("ok") == "OK");
            Check("loc: about label uses app version (en)",
                Loc.T("about", Program.VersionNumber()) == "About (v" + Program.VersionNumber() + ") ...");
            Check("loc: en day and duration",
                Loc.T("today") == "Today" && Loc.T("previewIn", Loc.T("durHM", 1, 30)) == "in 1 h 30 min");
            Check("loc: en duration", Loc.T("durHM", 1, 30) == "1 h 30 min");
            Check("loc: missing key returns key", Loc.T("missingKey") == "missingKey");
            Loc.Lang = "ru";
            Check("loc: missing key falls back to en", Loc.T("missingKey") == "missingKey");
            Loc.Lang = "en";
        }

        private static void RunLeaseTests()
        {
            Loc.Lang = "en";
            DateTime now = new DateTime(2026, 12, 29, 10, 0, 0);
            var leases = new LeaseRegistry();

            LeaseReply hold = LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"hold\",\"id\":\"opencode\",\"ttl\":300,\"reason\":\"agent run\"}", now, false);
            Check("lease protocol: hold registers lease",
                hold.Changed && hold.Reply.Contains("\"ok\":true") && leases.Contains("opencode"));
            Check("lease protocol: hold reply has ttl and remaining",
                hold.Reply.Contains("\"ttl\":300") && hold.Reply.Contains("\"expiresIn\":300"));
            Check("lease: ttl expiry boundary",
                leases.AnyActive(now.AddSeconds(299)) && !leases.AnyActive(now.AddSeconds(300)));

            DateTime refreshAt = now.AddSeconds(10);
            LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"hold\",\"id\":\"opencode\",\"ttl\":60}", refreshAt, false);
            var active = leases.Active(refreshAt);
            Check("lease: repeated hold refreshes ttl and keeps reason",
                active.Count == 1 && active[0].RemainingSeconds(refreshAt) == 60 &&
                active[0].Reason == "agent run");

            LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"hold\",\"id\":\"idea:proj\"}", refreshAt, false);
            LeaseReply other = LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"hold\",\"id\":\"idea:proj\"}", refreshAt.AddDays(30), false);
            Check("lease: hold without ttl is indefinite",
                other.Changed && leases.AnyActive(refreshAt.AddDays(30)));

            LeaseReply release = LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"release\",\"id\":\"opencode\"}", refreshAt, false);
            Check("lease protocol: release removes only the named lease",
                release.Changed && release.Reply.Contains("\"released\":true") &&
                !leases.Contains("opencode") && leases.Contains("idea:proj"));
            LeaseReply absent = LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"release\",\"id\":\"opencode\"}", refreshAt, false);
            Check("lease protocol: releasing absent lease is idempotent",
                !absent.Changed && absent.Reply.Contains("\"ok\":true") &&
                absent.Reply.Contains("\"released\":false"));

            LeaseReply status = LeaseProtocol.Process(leases, "{\"v\":1,\"cmd\":\"status\"}", refreshAt, true);
            Check("lease protocol: status reports manual, combined and leases",
                status.Reply.Contains("\"manual\":true") && status.Reply.Contains("\"combined\":true") &&
                status.Reply.Contains("\"id\":\"idea:proj\"") && status.Reply.Contains("\"source\":\"explicit\""));
            var emptyLeases = new LeaseRegistry();
            LeaseReply statusOff = LeaseProtocol.Process(emptyLeases, "{\"v\":1,\"cmd\":\"status\"}", refreshAt, false);
            Check("lease protocol: status can be off",
                statusOff.Reply.Contains("\"manual\":false") && statusOff.Reply.Contains("\"combined\":false") &&
                statusOff.Reply.Contains("\"leases\":[]"));

            leases.Hold("watch:C:\\App\\Tool.exe", 0, "Tool.exe", refreshAt, LeaseKind.Watched);
            LeaseReply watchedStatus = LeaseProtocol.Process(leases, "{\"v\":1,\"cmd\":\"status\"}", refreshAt, false);
            Check("lease protocol: status labels watched source",
                watchedStatus.Reply.Contains("\"source\":\"watched\""));

            LeaseReply badJson = LeaseProtocol.Process(leases, "not json", now, false);
            Check("lease protocol: rejects malformed json",
                badJson.Reply.Contains("\"ok\":false") && badJson.Reply.Contains(Loc.T("errLeaseJson")));
            LeaseReply badVersion = LeaseProtocol.Process(leases, "{\"v\":2,\"cmd\":\"status\"}", now, false);
            Check("lease protocol: rejects unsupported version",
                badVersion.Reply.Contains(Loc.T("errLeaseVersion")));
            LeaseReply noId = LeaseProtocol.Process(leases, "{\"v\":1,\"cmd\":\"hold\"}", now, false);
            Check("lease protocol: requires lease id", noId.Reply.Contains(Loc.T("errLeaseId")));
            LeaseReply negativeTtl = LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"hold\",\"id\":\"x\",\"ttl\":-1}", now, false);
            LeaseReply fractionalTtl = LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"hold\",\"id\":\"x\",\"ttl\":1.5}", now, false);
            LeaseReply hugeTtl = LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"hold\",\"id\":\"x\",\"ttl\":31536001}", now, false);
            Check("lease protocol: rejects invalid ttl",
                negativeTtl.Reply.Contains(Loc.T("errLeaseTtl")) &&
                fractionalTtl.Reply.Contains(Loc.T("errLeaseTtl")) &&
                hugeTtl.Reply.Contains(Loc.T("errLeaseTtl")));
            LeaseReply unknown = LeaseProtocol.Process(leases,
                "{\"v\":1,\"cmd\":\"nope\",\"id\":\"x\"}", now, false);
            Check("lease protocol: rejects unknown command", unknown.Reply.Contains(Loc.T("errLeaseCmd", "nope")));

            Check("json: quote escapes control characters",
                Json.Quote("a\"b\\c\n") == "\"a\\\"b\\\\c\\n\"");
            Dictionary<string, object> parsed = Json.ParseFlatObject(
                "{\"s\":\"a\\\"b\\\\c\\n\",\"n\":300,\"b\":true,\"z\":null}");
            Check("json: parses flat object values",
                (string)parsed["s"] == "a\"b\\c\n" && Convert.ToInt32(parsed["n"]) == 300 &&
                (bool)parsed["b"] && parsed["z"] == null && LeaseProtocol.LooksLikeJson("  {\"v\":1}"));

            var releaseLeases = new LeaseRegistry();
            releaseLeases.Hold("a", 0, "", now, LeaseKind.Explicit);
            releaseLeases.Hold("b", 0, "", now, LeaseKind.Explicit);
            Check("lease registry: release all clears every lease",
                releaseLeases.ReleaseAll() == 2 && !releaseLeases.AnyActive(now) &&
                releaseLeases.ReleaseAll() == 0);
        }

        private static void RunLeaseSleepRuleTests()
        {
            DateTime sleepAt = new DateTime(2026, 12, 29, 10, 30, 0);
            DateTime endAt = new DateTime(2026, 12, 29, 11, 0, 0);
            TimeSpan duration = TimeSpan.FromMinutes(30);

            Check("sleep rules: deferred while lease active at due time",
                LeaseSleepRules.IsDeferred(sleepAt, true, endAt) &&
                !LeaseSleepRules.IsDeferred(sleepAt, false, endAt) &&
                !LeaseSleepRules.IsDeferred(sleepAt, true, new DateTime(2026, 12, 29, 10, 29, 59)));
            Check("sleep rules: prolong after work uses supplied duration",
                LeaseSleepRules.AdjustAfterLeasesEnd(sleepAt, duration, LeaseSleepMode.Prolong, endAt) ==
                endAt.Add(duration));
            Check("sleep rules: soon after work sleeps after 5 seconds",
                LeaseSleepRules.AdjustAfterLeasesEnd(sleepAt, duration, LeaseSleepMode.Soon, endAt) ==
                endAt.AddSeconds(LeaseSleepRules.SoonSeconds));
            Check("sleep rules: future timer is unchanged when leases end",
                LeaseSleepRules.AdjustAfterLeasesEnd(sleepAt, duration, LeaseSleepMode.Prolong,
                    new DateTime(2026, 12, 29, 10, 0, 0)) == sleepAt &&
                LeaseSleepRules.AdjustAfterLeasesEnd(DateTime.MinValue, duration, LeaseSleepMode.Prolong,
                    endAt) == DateTime.MinValue);
            Check("sleep rules: missing duration falls back to one minute",
                LeaseSleepRules.AdjustAfterLeasesEnd(sleepAt, TimeSpan.Zero, LeaseSleepMode.Prolong, endAt) ==
                endAt.AddMinutes(1));
            Check("sleep rules: mode parsing accepts new names and legacy values",
                LeaseSleepRules.ParseMode(null) == LeaseSleepMode.Prolong &&
                LeaseSleepRules.ParseMode("prolong") == LeaseSleepMode.Prolong &&
                LeaseSleepRules.ParseMode("countdown") == LeaseSleepMode.Prolong &&
                LeaseSleepRules.ParseMode("restart") == LeaseSleepMode.Prolong &&
                LeaseSleepRules.ParseMode("SOON") == LeaseSleepMode.Soon &&
                LeaseSleepRules.ParseMode("grace") == LeaseSleepMode.Soon &&
                LeaseSleepRules.ModeToken(LeaseSleepMode.Prolong) == "prolong" &&
                LeaseSleepRules.ModeToken(LeaseSleepMode.Soon) == "soon" &&
                LeaseSleepRules.ToggleMode(LeaseSleepMode.Prolong) == LeaseSleepMode.Soon &&
                LeaseSleepRules.NormalizeMode("countdown") == "prolong" &&
                LeaseSleepRules.NormalizeMode("grace") == "soon");
        }

        private static void RunWatchedProgramTests()
        {
            string path = @"C:\Temp\Tools\Worker.exe";
            string normalized = WatchedPrograms.NormalizePath("  \"" + path + "\"  ");
            Check("watched: normalizes quoted path", normalized == path);
            Check("watched: lease id uses watch prefix",
                WatchedPrograms.LeaseId(path) == "watch:" + path);

            var paths = new System.Collections.Generic.List<string>();
            paths = WatchedPrograms.AddPath(paths, path);
            paths = WatchedPrograms.AddPath(paths, path.ToUpperInvariant());
            Check("watched: adding same path twice deduplicates", paths.Count == 1);
            paths = WatchedPrograms.RemovePath(paths, path.ToLowerInvariant());
            Check("watched: removes path case-insensitively", paths.Count == 0);

            var savedWatched = Loc.GetWatchedPaths();
            Loc.SetWatchedPaths(new[] { path });
            var loadedWatched = Loc.GetWatchedPaths();
            Check("watched: settings store round-trips paths",
                loadedWatched.Count == 1 && loadedWatched[0] == path);
            Loc.SetWatchedPaths(savedWatched);

            string self = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
            var statuses = WatchedPrograms.Check(new[] { self, @"C:\pcoffee-does-not-exist\Nope.exe" });
            Check("watched: detects running process by full path",
                statuses.Count == 2 && statuses[0].Running && statuses[0].Pids.Length > 0 &&
                !statuses[1].Running);

            Point clamped = WindowPlacement.Clamp(new Point(-100000, -100000), new Size(800, 600));
            bool onScreen = false;
            foreach (Screen screen in Screen.AllScreens)
                if (screen.WorkingArea.Contains(clamped)) { onScreen = true; break; }
            Check("window placement: clamps off-screen position onto a working area", onScreen);
        }

        private static void RunAutostartTests()
        {
            Check("autostart: quoted tray executable with --tray",
                Autostart.BuildCommand(@"C:\Program Files\pcoffee\pcoffee.exe") ==
                "\"C:\\Program Files\\pcoffee\\pcoffee.exe\" --tray");
            Check("autostart: simple path",
                Autostart.BuildCommand(@"C:\pcoffee\pcoffee.exe") == "\"C:\\pcoffee\\pcoffee.exe\" --tray");
        }

        private static void RunPowerConfirmTests()
        {
            var state = new PowerConfirm();
            Check("power confirm: first click arms, second executes",
                !state.Click("hibernateItem") && state.Armed == "hibernateItem" &&
                state.Click("hibernateItem") && state.Armed == null);
            Check("power confirm: clicking another item moves the arm",
                !state.Click("shutdownItem") && !state.Click("restartItem") &&
                state.Armed == "restartItem" && state.Click("restartItem"));
            state.Reset();
            Check("power confirm: reset clears the arm",
                !state.Click("restartItem") && state.Armed == "restartItem" &&
                ResetAndCheckCleared(state));
        }

        private static bool ResetAndCheckCleared(PowerConfirm state)
        {
            state.Reset();
            return state.Armed == null;
        }

        private static TextBox TargetBox(TimePickerForm form)
        {
            TextBox box = FindControl<TextBox>(form);
            if (box == null) throw new InvalidOperationException("target box not found");
            return box;
        }

        private static void TypeGlobal(TimePickerForm form, string text)
        {
            MethodInfo handler = typeof(TimePickerForm).GetMethod("OnGlobalKeyPress",
                BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (char c in text)
                handler.Invoke(form, new object[] { form, new KeyPressEventArgs(c) });
        }

        private static void ResetIdle(TimePickerForm form)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(TimePickerForm).GetField("_lastInputUtc", flags).SetValue(form, DateTime.MinValue);
        }

        private static void TypeInField(TimePickerForm form, string keys)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            MethodInfo sep = typeof(TimePickerForm).GetMethod("InsertClockSeparator", flags);
            TextBox box = TargetBox(form);
            foreach (char c in keys)
            {
                if (c == '.' || c == ',' || c == '-' || c == ':')
                {
                    sep.Invoke(form, null);
                    continue;
                }
                int pos = Math.Min(box.SelectionStart, box.Text.Length);
                int len = Math.Min(box.SelectionLength, box.Text.Length - pos);
                box.Text = box.Text.Remove(pos, len).Insert(pos, c.ToString());
                box.SelectionStart = pos + 1;
                box.SelectionLength = 0;
            }
        }

        private static void Accept(TimePickerForm form)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(TimePickerForm).GetMethod("AcceptDialog", flags).Invoke(form, null);
        }

        private static CheckBox RememberBox(TimePickerForm form)
        {
            return FindControl<CheckBox>(form);
        }

        private static T FindControl<T>(Control root) where T : Control
        {
            foreach (Control c in root.Controls)
            {
                T match = c as T;
                if (match != null) return match;
                T nested = FindControl<T>(c);
                if (nested != null) return nested;
            }
            return null;
        }

        private static Label FindLabel(Control root, string text)
        {
            foreach (Control c in root.Controls)
            {
                Label label = c as Label;
                if (label != null && label.Text == text) return label;
                Label nested = FindLabel(c, text);
                if (nested != null) return nested;
            }
            return null;
        }

        private static Button FindButton(TimePickerForm form, string text)
        {
            foreach (Control c in form.Controls)
            {
                Button button = c as Button;
                if (button != null && button.Text == text) return button;
            }
            return null;
        }

        private static TrackBar FindSlider(TimePickerForm form)
        {
            foreach (Control c in form.Controls)
            {
                TrackBar bar = c as TrackBar;
                if (bar != null) return bar;
            }
            return null;
        }

        private static void Click(Button button)
        {
            MethodInfo onClick = typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
            onClick.Invoke(button, new object[] { EventArgs.Empty });
        }

        private static void RunPickerTests()
        {
            Loc.Lang = "en";
            DateTime now = new DateTime(2026, 12, 26, 10, 7, 0);
            using (var form = new TimePickerForm("t", now, 90))
            {
                Check("picker: starts with duration in hours and concrete time",
                    form.IsValid && form.IsRelative && form.DurationMinutes == 90 &&
                    TargetBox(form).Text == "11:37");
                Check("picker: day is next to time, caption is duration only",
                    FindLabel(form, Loc.T("today")) != null &&
                    FindLabel(form, Loc.T("previewIn", Loc.T("durHM", 1, 30))) != null &&
                    FindLabel(form, Loc.T("today") + " · " + Loc.T("previewIn", Loc.T("durHM", 1, 30))) == null);
                Check("picker: no mode tabs and no remember checkbox",
                    FindButton(form, "In") == null && FindButton(form, "At") == null &&
                    RememberBox(form) == null);
                Label hint = FindLabel(form, Loc.T("inputHint"));
                Panel hintCard = hint != null ? hint.Parent as Panel : null;
                TrackBar slider = FindSlider(form);
                Check("picker: hint is at the bottom inside its card",
                    hint != null && hintCard != null && slider != null &&
                    hintCard.Top > slider.Bottom && hintCard.Bottom <= form.ClientSize.Height &&
                    hintCard.Right <= form.ClientSize.Width && hint.Bottom <= hintCard.ClientSize.Height);
                Check("picker: hint card and countdown indicator exist",
                    hintCard != null && form.Controls.Find("inputCountdown", true).Length == 1);

                TypeGlobal(form, "365");
                Check("picker: global typing 365 becomes 6 h 5 min and concrete time",
                    form.IsValid && form.IsRelative && form.DurationMinutes == 365 &&
                    TargetBox(form).Text == "16:12" && slider.Value == 365 &&
                    form.CountdownFraction > 0.9);
                Check("picker: 365 caption shows hours",
                    FindLabel(form, Loc.T("previewIn", Loc.T("durHM", 6, 5))) != null);

                ResetIdle(form);
                TypeGlobal(form, "25");
                Check("picker: global typing 25 means 25 minutes",
                    form.IsRelative && form.DurationMinutes == 25 && TargetBox(form).Text == "10:32");

                using (var g = new TimePickerForm("t", now, 90))
                {
                    TypeGlobal(g, "22");
                    TypeGlobal(g, ".");
                    Check("picker: global separator converts to colon without focusing field",
                        TargetBox(g).Text == "22:" && !TargetBox(g).Focused &&
                        g.CountdownFraction > 0.9);
                    TypeGlobal(g, "50");
                    Check("picker: global clock entry completes while field stays unfocused",
                        TargetBox(g).Text == "22:50" && g.IsValid && !g.IsRelative &&
                        g.ClockTime == new DateTime(2026, 12, 26, 22, 50, 0) &&
                        !TargetBox(g).Focused);
                }
                using (var g = new TimePickerForm("t", now, 90))
                {
                    TypeGlobal(g, "22,50");
                    Check("picker: global comma separator becomes colon",
                        TargetBox(g).Text == "22:50" && g.IsValid && !g.IsRelative);
                }
                using (var g = new TimePickerForm("t", now, 90))
                {
                    TypeGlobal(g, "22-50");
                    Check("picker: global dash separator becomes colon",
                        TargetBox(g).Text == "22:50" && g.IsValid && !g.IsRelative);
                }
                using (var g = new TimePickerForm("t", now, 90))
                {
                    TypeGlobal(g, ".30");
                    Check("picker: global leading separator starts from 0:",
                        TargetBox(g).Text == "0:30" && g.IsValid && !g.IsRelative &&
                        g.ClockTime == new DateTime(2026, 12, 27, 0, 30, 0));
                    Accept(g);
                    Check("picker: accepted global clock normalizes to 00:30", TargetBox(g).Text == "00:30");
                }
                using (var g = new TimePickerForm("t", now, 90))
                {
                    TypeGlobal(g, "0..2");
                    Check("picker: global repeated separator is ignored",
                        TargetBox(g).Text == "0:2" && g.IsValid && !g.IsRelative &&
                        g.ClockTime == new DateTime(2026, 12, 27, 0, 2, 0));
                    Accept(g);
                    Check("picker: accepted 0:2 normalizes to 00:02", TargetBox(g).Text == "00:02");
                }
                using (var g = new TimePickerForm("t", now, 90))
                {
                    TypeGlobal(g, "22:");
                    Check("picker: incomplete global clock is invalid", !g.IsValid);
                    Stopwatch sw = Stopwatch.StartNew();
                    while (g.CountdownFraction > 0 && sw.ElapsedMilliseconds < 4000)
                    {
                        Application.DoEvents();
                        Thread.Sleep(10);
                    }
                    Check("picker: incomplete global entry restores previous value on timeout",
                        g.IsValid && g.IsRelative && g.DurationMinutes == 90 &&
                        TargetBox(g).Text == "11:37");
                }
                using (var g = new TimePickerForm("t", now, 90))
                {
                    TypeGlobal(g, "0:2");
                    Check("picker: short global clock accepted", g.IsValid && !g.IsRelative);
                    Stopwatch sw = Stopwatch.StartNew();
                    while (g.CountdownFraction > 0 && sw.ElapsedMilliseconds < 4000)
                    {
                        Application.DoEvents();
                        Thread.Sleep(10);
                    }
                    Check("picker: valid global clock normalizes when timeout ends",
                        g.IsValid && !g.IsRelative && TargetBox(g).Text == "00:02" &&
                        g.ClockTime == new DateTime(2026, 12, 27, 0, 2, 0));
                }

                ResetIdle(form);
                TypeGlobal(form, "0");
                Button ok = FindButton(form, "OK");
                Check("picker: zero minutes is invalid", !form.IsValid && !form.IsRelative &&
                    ok != null && !ok.Enabled && FindLabel(form, Loc.T("inputInvalid")) != null);

                ResetIdle(form);
                TypeGlobal(form, "21123351521");
                Check("picker: huge number cannot be entered",
                    !form.IsValid && ok != null && !ok.Enabled &&
                    TargetBox(form).MaxLength <= 5 &&
                    FindLabel(form, Loc.T("inputTooLong")) != null);
                TypeGlobal(form, "\b");
                Check("picker: backspace recovers from too-long quick entry",
                    form.IsValid && form.IsRelative && form.DurationMinutes == 211);

                ResetIdle(form);
                TargetBox(form).Text = "22,50";
                Check("picker: comma clock syntax accepted in field",
                    form.IsValid && !form.IsRelative &&
                    form.ClockTime == new DateTime(2026, 12, 26, 22, 50, 0));
                Check("picker: clock edit updates duration slider",
                    slider.Value == 763 && FindLabel(form, Loc.T("previewIn", Loc.T("durHM", 12, 43))) != null);

                TargetBox(form).Text = "22.50";
                Check("picker: 22.50 in clock field", !form.IsRelative &&
                    form.ClockTime == new DateTime(2026, 12, 26, 22, 50, 0));
                TargetBox(form).Text = "22:50";
                Check("picker: 22:50 in clock field", !form.IsRelative &&
                    form.ClockTime == new DateTime(2026, 12, 26, 22, 50, 0));
                TargetBox(form).Text = "22-50";
                Check("picker: 22-50 in clock field", !form.IsRelative &&
                    form.ClockTime == new DateTime(2026, 12, 26, 22, 50, 0));
                TargetBox(form).Text = "22:53";
                Check("picker: exact typed minute is preserved", !form.IsRelative &&
                    form.ClockTime == new DateTime(2026, 12, 26, 22, 53, 0));
                TargetBox(form).Text = "09:15";
                Check("picker: passed clock time rolls to tomorrow and shows day",
                    !form.IsRelative && form.ClockTime == new DateTime(2026, 12, 27, 9, 15, 0) &&
                    FindLabel(form, Loc.T("tomorrow")) != null);
                TargetBox(form).Text = "10:08";
                Check("picker: next minute near now stays today",
                    !form.IsRelative && form.ClockTime == new DateTime(2026, 12, 26, 10, 8, 0) &&
                    FindSlider(form).Value == 1 && FindLabel(form, Loc.T("today")) != null);
                TargetBox(form).Text = "10:07";
                Check("picker: current minute rolls to tomorrow",
                    !form.IsRelative && form.ClockTime == new DateTime(2026, 12, 27, 10, 7, 0) &&
                    FindSlider(form).Value == 1440 && FindLabel(form, Loc.T("tomorrow")) != null);
                TargetBox(form).Text = "25.50";
                Check("picker: out-of-range clock time is rejected",
                    !form.IsValid && ok != null && !ok.Enabled &&
                    FindLabel(form, Loc.T("timeInvalid")) != null);
                TargetBox(form).Text = "99999";
                Check("picker: long numeric field text is rejected as too long",
                    TargetBox(form).MaxLength <= 5 && !form.IsValid && ok != null && !ok.Enabled &&
                    FindLabel(form, Loc.T("inputTooLong")) != null);
                TargetBox(form).Text = "125";
                Check("picker: plain digits in field mean relative minutes",
                    form.IsValid && form.IsRelative && form.DurationMinutes == 125 &&
                    form.ClockTime == new DateTime(2026, 12, 26, 12, 12, 0) &&
                    FindLabel(form, Loc.T("previewIn", Loc.T("durHM", 2, 5))) != null);

                TargetBox(form).Text = "11:00";
                Check("picker: valid clock text restores state",
                    form.IsValid && !form.IsRelative && form.ClockTime == new DateTime(2026, 12, 26, 11, 0, 0));
                FindSlider(form).Value = 200;
                Check("picker: moving slider sets duration and concrete time",
                    form.IsValid && form.IsRelative && form.DurationMinutes == 200 &&
                    TargetBox(form).Text == "13:27" &&
                    FindLabel(form, Loc.T("previewIn", Loc.T("durHM", 3, 20))) != null);
                TypeGlobal(form, "25");
                Check("picker: typing digits after slider replaces value",
                    form.IsRelative && form.DurationMinutes == 25 && TargetBox(form).Text == "10:32");

                ResetIdle(form);
                TypeGlobal(form, "365");
                Button plus = FindButton(form, "+10 min");
                Button minus = FindButton(form, "-10 min");
                Button preset2 = FindButton(form, "2 hours");
                Button preset5 = FindButton(form, "5 hours");
                Check("picker: step and five-hour preset buttons exist",
                    plus != null && minus != null && preset2 != null && preset5 != null);
                if (plus != null) Click(plus);
                Check("picker: +10 min preserves exact minute",
                    form.DurationMinutes == 375 && TargetBox(form).Text == "16:22");
                if (minus != null) Click(minus);
                Check("picker: -10 min preserves exact minute",
                    form.DurationMinutes == 365 && TargetBox(form).Text == "16:12");
                if (preset2 != null) Click(preset2);
                Check("picker: 2 hours preset sets duration and time",
                    form.IsRelative && form.DurationMinutes == 120 && TargetBox(form).Text == "12:07");
                if (preset5 != null) Click(preset5);
                Check("picker: 5 hours preset sets duration and time",
                    form.IsRelative && form.DurationMinutes == 300 && TargetBox(form).Text == "15:07");
            }

            Check("picker: input resets after 2 seconds",
                !TimePickerForm.ShouldRestartEntry(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    new DateTime(2026, 1, 1, 0, 0, 1, 900, DateTimeKind.Utc)) &&
                TimePickerForm.ShouldRestartEntry(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    new DateTime(2026, 1, 1, 0, 0, 2, DateTimeKind.Utc)) &&
                TimePickerForm.ShouldRestartEntry(DateTime.MinValue, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

            using (var form = new TimePickerForm("t", now, 60))
            {
                TargetBox(form).Text = "";
                TargetBox(form).SelectionStart = 0;
                TypeInField(form, "22.50");
                Check("picker: dot in field becomes colon",
                    TargetBox(form).Text == "22:50" && !form.IsRelative &&
                    form.ClockTime == new DateTime(2026, 12, 26, 22, 50, 0));
                Check("picker: field editing does not run quick-entry countdown",
                    form.CountdownFraction == 0);
            }
            using (var form = new TimePickerForm("t", now, 60))
            {
                TargetBox(form).Text = "";
                TargetBox(form).SelectionStart = 0;
                TypeInField(form, "22,50");
                Check("picker: comma in field becomes colon",
                    TargetBox(form).Text == "22:50" && !form.IsRelative);
            }
            using (var form = new TimePickerForm("t", now, 60))
            {
                TargetBox(form).Text = "";
                TargetBox(form).SelectionStart = 0;
                TypeInField(form, "22-50");
                Check("picker: dash in field becomes colon",
                    TargetBox(form).Text == "22:50" && !form.IsRelative);
            }
            using (var form = new TimePickerForm("t", now, 60))
            {
                TargetBox(form).Text = "";
                TargetBox(form).SelectionStart = 0;
                TypeInField(form, "0..2");
                Check("picker: repeated separator is ignored", TargetBox(form).Text == "0:2");
                Check("picker: 0:2 parses as 00:02 tomorrow",
                    form.IsValid && !form.IsRelative &&
                    form.ClockTime == new DateTime(2026, 12, 27, 0, 2, 0));
                Accept(form);
                Check("picker: accepted 0:2 normalizes to 00:02", TargetBox(form).Text == "00:02");
            }
            using (var form = new TimePickerForm("t", now, 90))
            {
                TargetBox(form).Text = "";
                TargetBox(form).SelectionStart = 0;
                TypeInField(form, ".30");
                Check("picker: leading separator starts from 0:",
                    TargetBox(form).Text == "0:30" && form.IsValid && !form.IsRelative);
            }
            using (var form = new TimePickerForm("t", now, 60))
            {
                TargetBox(form).Text = "125";
                Check("picker: relative field value is kept as relative on accept",
                    form.IsRelative && form.DurationMinutes == 125);
                Accept(form);
                Check("picker: accepted relative field shows concrete time",
                    TargetBox(form).Text == "12:12" && form.IsRelative && form.DurationMinutes == 125);
            }
            using (var form = new TimePickerForm("t", now, 90))
            {
                form.ActiveControl = TargetBox(form);
                TargetBox(form).Text = "125";
                BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(TimePickerForm).GetMethod("ReleaseFieldFocus", flags).Invoke(form, null);
                Check("picker: clicking outside input drops focus and normalizes field",
                    form.ActiveControl == null && TargetBox(form).Text == "12:12" &&
                    form.IsRelative && form.DurationMinutes == 125);
                TypeGlobal(form, "25");
                Check("picker: quick timed entry works after focus is dropped",
                    form.IsRelative && form.DurationMinutes == 25 &&
                    form.CountdownFraction > 0.9);
            }
            using (var form = new TimePickerForm("t", now, 60))
            {
                TargetBox(form).Text = "22,50";
                Accept(form);
                Check("picker: comma input is normalized to colon on accept",
                    TargetBox(form).Text == "22:50" && !form.IsRelative);
            }
            using (var form = new TimePickerForm("t", now, 60))
            {
                TypeGlobal(form, "25");
                Stopwatch sw = Stopwatch.StartNew();
                while (form.CountdownFraction > 0 && sw.ElapsedMilliseconds < 4000)
                {
                    Application.DoEvents();
                    Thread.Sleep(20);
                }
                sw.Stop();
                Check("picker: countdown indicator drains in about 2 seconds",
                    sw.ElapsedMilliseconds >= 1800 && sw.ElapsedMilliseconds <= 2600);
            }

            Loc.Lang = "ru";
            using (var form = new TimePickerForm("t", now, 60))
            {
                Button ok = FindButton(form, "ОК");
                Button cancel = FindButton(form, "Отмена");
                Button preset5 = FindButton(form, "5 часов");
                Check("picker: ru buttons and five-hour preset localized",
                    ok != null && cancel != null && preset5 != null);
                Label hint = FindLabel(form, Loc.T("inputHint"));
                Panel hintCard = hint != null ? hint.Parent as Panel : null;
                TrackBar slider = FindSlider(form);
                Check("picker: ru hint fits bottom card",
                    hint != null && hintCard != null && slider != null &&
                    hintCard.Top > slider.Bottom && hintCard.Bottom <= form.ClientSize.Height &&
                    hintCard.Right <= form.ClientSize.Width && hint.Bottom <= hintCard.ClientSize.Height);
                Check("picker: ru countdown indicator sits bottom-left",
                    form.Controls.Find("inputCountdown", true).Length == 1 &&
                    form.Controls.Find("inputCountdown", true)[0].Left < ok.Left);
                TypeGlobal(form, "365");
                Check("picker: ru conversion caption in hours",
                    FindLabel(form, Loc.T("previewIn", Loc.T("durHM", 6, 5))) != null);
            }
            Loc.Lang = "en";
        }
    }
}
