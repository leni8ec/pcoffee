using System;
using System.Drawing;
using System.Reflection;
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
            RunLocalizationTests();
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

        private static void RunLocalizationTests()
        {
            Loc.Lang = "ru";
            Check("loc: ru ok", Loc.T("ok") == "ОК");
            Check("loc: ru preview", Loc.T("previewToday", "22:50") == "Сегодня в 22:50");
            Check("loc: ru duration", Loc.T("durHM", 1, 30) == "1 ч 30 мин");
            Loc.Lang = "en";
            Check("loc: en ok", Loc.T("ok") == "OK");
            Check("loc: en duration", Loc.T("durHM", 1, 30) == "1 h 30 min");
            Check("loc: missing key returns key", Loc.T("missingKey") == "missingKey");
            Loc.Lang = "ru";
            Check("loc: missing key falls back to en", Loc.T("missingKey") == "missingKey");
            Loc.Lang = "en";
        }

        private static NumericUpDown Spin(TimePickerForm form, int index)
        {
            int found = 0;
            foreach (Control c in form.Controls)
            {
                NumericUpDown spin = c as NumericUpDown;
                if (spin == null) continue;
                if (found == index) return spin;
                found++;
            }
            throw new InvalidOperationException("spin not found");
        }

        private static CheckBox RememberBox(TimePickerForm form)
        {
            foreach (Control c in form.Controls)
            {
                CheckBox box = c as CheckBox;
                if (box != null) return box;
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
            DateTime now = new DateTime(2026, 12, 26, 10, 7, 30);
            using (var form = new TimePickerForm("t", "Hours", "Minutes", true, now, 60, false, "Remember", true))
            {
                Check("picker: absolute starts at now + 1h snapped",
                    form.ClockTime == new DateTime(2026, 12, 26, 11, 10, 0));
                Spin(form, 0).Value = 22;
                Spin(form, 1).Value = 50;
                Check("picker: absolute 22:50 stays 22:50",
                    form.ClockTime == new DateTime(2026, 12, 26, 22, 50, 0));
            }
            using (var form = new TimePickerForm("t", "Hours", "Minutes", true, now, 60, false, "Remember", true))
            {
                Spin(form, 0).Value = 10;
                Spin(form, 1).Value = 8;
                Check("picker: absolute near now does not jump a day",
                    form.ClockTime == new DateTime(2026, 12, 26, 10, 10, 0));
            }
            using (var form = new TimePickerForm("t", "Hours", "Minutes", true,
                new DateTime(2026, 12, 26, 23, 50, 0), 60, false, "Remember", true))
            {
                Check("picker: absolute past midnight rolls to tomorrow",
                    form.ClockTime == new DateTime(2026, 12, 27, 0, 50, 0));
            }
            using (var form = new TimePickerForm("t", "Hours", "Minutes", true, now, 60, false, "Remember", true))
            {
                Spin(form, 0).Value = 23;
                Spin(form, 1).Value = 59;
                Check("picker: absolute 23:59 rounds to tomorrow 00:00",
                    form.ClockTime == new DateTime(2026, 12, 27, 0, 0, 0));
            }

            bool rememberCallback = true;
            using (var form = new TimePickerForm("t", "Hours", "Minutes", false, now, 90, true, "Remember last value", true,
                delegate(bool checkedState) { rememberCallback = checkedState; }))
            {
                Check("picker: relative starts at 90", form.DurationMinutes == 90);
                CheckBox box = RememberBox(form);
                Check("picker: remember checkbox in layout and checked by default",
                    box != null && box.Checked && box.Text == "Remember last value" &&
                    box.Bottom <= form.ClientSize.Height && box.Right <= form.ClientSize.Width);
                if (box != null) box.Checked = false;
                Check("picker: unchecking remember notifies callback",
                    !rememberCallback && !form.RememberChecked);
                Spin(form, 0).Value = 24;
                Spin(form, 1).Value = 0;
                Check("picker: relative 24:00 is 1440 min", form.DurationMinutes == 1440);
                Spin(form, 1).Value = 30;
                Check("picker: relative clamps to 1440 min", form.DurationMinutes == 1440);
                Spin(form, 0).Value = 1;
                Spin(form, 1).Value = 37;
                Check("picker: relative snaps 1:37 to 100 min", form.DurationMinutes == 100);
                Button plus = FindButton(form, "+10 min");
                Button preset = FindButton(form, "2 hours");
                Check("picker: step and preset buttons exist", plus != null && preset != null);
                if (plus != null) Click(plus);
                Check("picker: +10 min button", form.DurationMinutes == 110);
                if (preset != null) Click(preset);
                Check("picker: 2 hours preset", form.DurationMinutes == 120);
            }
            using (var form = new TimePickerForm("t", "Hours", "Minutes", true,
                new DateTime(2026, 12, 26, 21, 50, 0), 60, true, "Remember last value", true))
            {
                TrackBar slider = FindSlider(form);
                Check("picker: unified dialog starts in absolute mode",
                    !form.IsRelative && form.ClockTime == new DateTime(2026, 12, 26, 22, 50, 0));
                Check("picker: absolute slider starts near future, not at day end",
                    slider != null && slider.Maximum == 143 && slider.Value == 5);
                slider.Value = 0;
                Check("picker: absolute slider left reaches next ten-minute mark",
                    form.ClockTime == new DateTime(2026, 12, 26, 22, 0, 0));
                slider.Value = 11;
                DateTime at2350 = form.ClockTime;
                Check("picker: absolute slider moves forward monotonically",
                    at2350 == new DateTime(2026, 12, 26, 23, 50, 0) &&
                    at2350 > new DateTime(2026, 12, 26, 22, 0, 0));
                slider.Value = 143;
                Check("picker: absolute slider covers the next 24 hours",
                    form.ClockTime == new DateTime(2026, 12, 27, 21, 50, 0));
                slider.Value = 0;
                Button minus = FindButton(form, "-10 min");
                if (minus != null) Click(minus);
                Check("picker: absolute step left cannot jump to tomorrow",
                    slider.Value == 0 && form.ClockTime == new DateTime(2026, 12, 26, 22, 0, 0));
                int absoluteHeight = form.ClientSize.Height;
                Button toRelative = FindButton(form, "In");
                Check("picker: mode switch buttons exist", toRelative != null && FindButton(form, "At") != null);
                if (toRelative != null) Click(toRelative);
                Check("picker: switching absolute to relative keeps the moment",
                    form.IsRelative && form.DurationMinutes == 10);
                Check("picker: relative layout is taller with presets and remember",
                    form.ClientSize.Height > absoluteHeight);
                Button toAbsolute = FindButton(form, "At");
                if (toAbsolute != null) Click(toAbsolute);
                Check("picker: switching back restores absolute moment",
                    !form.IsRelative && form.ClockTime == new DateTime(2026, 12, 26, 22, 0, 0));
            }
            using (var form = new TimePickerForm("t", "Hours", "Minutes", false, now, 90, true, "Remember", true))
            {
                Button toAbsolute = FindButton(form, "At");
                if (toAbsolute != null) Click(toAbsolute);
                Check("picker: relative 90 min switches to clock time",
                    !form.IsRelative && form.ClockTime == new DateTime(2026, 12, 26, 11, 40, 0));
                Button toRelative = FindButton(form, "In");
                if (toRelative != null) Click(toRelative);
                Check("picker: clock time switches back to rounded duration",
                    form.IsRelative && form.DurationMinutes == 90);
            }
            using (var form = new TimePickerForm("t", "Hours", "Minutes", false, now, 60, false, "Remember", true))
            {
                Check("picker: remember checkbox omitted when not requested", RememberBox(form) == null);
            }
            Loc.Lang = "ru";
            using (var form = new TimePickerForm("t", "Часы", "Минуты", false, now, 60, true, "Запомнить", true))
            {
                Button ok = FindButton(form, "ОК");
                Button cancel = FindButton(form, "Отмена");
                Check("picker: ru buttons localized", ok != null && cancel != null);
                CheckBox box = RememberBox(form);
                Check("picker: ru remember checkbox fits dialog",
                    box != null && box.Bottom <= form.ClientSize.Height && box.Right <= form.ClientSize.Width);
            }
            Loc.Lang = "en";
        }
    }
}
