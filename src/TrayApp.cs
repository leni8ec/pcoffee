using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Pcoffee
{
    internal sealed class TrayContext : ApplicationContext
    {
        private readonly string _pipeName;
        private readonly NotifyIcon _icon;
        private readonly Dictionary<string, Icon> _icons = new Dictionary<string, Icon>();
        private readonly System.Windows.Forms.Timer _exitTimer;

        private ToolStripMenuItem _menuToggle;
        private ToolStripMenuItem _menuDisplay;
        private ToolStripMenuItem _menuTheme;
        private ToolStripMenuItem _menuLang;
        private ToolStripMenuItem _resetAwake, _resetHold, _resetSleep;
        private ToolStripMenuItem _groupHold, _groupSleep, _groupAwake;

        private volatile bool _awake;
        private volatile bool _displayOn;
        private DateTime _holdUntil = DateTime.MinValue;
        private DateTime _wakeAt = DateTime.MinValue;
        private DateTime _sleepAt = DateTime.MinValue;
        private bool _wantExit;

        public TrayContext(string pipeName)
        {
            _pipeName = pipeName;
            var menu = new ContextMenuStrip();
            BuildMenu(menu);

            _icon = new NotifyIcon
            {
                Icon = GetIcon(),
                Text = TooltipText(),
                ContextMenuStrip = menu,
                Visible = true
            };
            _icon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) OnIconClick(null, EventArgs.Empty);
            };
            UpdateUI();

            _exitTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _exitTimer.Tick += delegate
            {
                if (!_wantExit) return;
                _exitTimer.Stop();
                _icon.Visible = false;
                _icon.Dispose();
                ExitThread();
            };
            _exitTimer.Start();

            new Thread(PipeLoop) { IsBackground = true }.Start();
            new Thread(HoldLoop) { IsBackground = true }.Start();
        }

        // Order: hold, sleep, awake (matches menu, help and status).
        private bool[] ActiveSlots()
        {
            return new[] { _awake && _holdUntil != DateTime.MinValue, _sleepAt != DateTime.MinValue, _wakeAt != DateTime.MinValue };
        }

        private int TimerCount()
        {
            bool[] a = ActiveSlots();
            return (a[0] ? 1 : 0) + (a[1] ? 1 : 0) + (a[2] ? 1 : 0);
        }

        private Icon GetIcon()
        {
            bool[] slots = ActiveSlots();
            string key = Loc.Theme + ":" + (_awake ? "1" : "0") + ":" +
                         (slots[0] ? "1" : "0") + (slots[1] ? "1" : "0") + (slots[2] ? "1" : "0");
            Icon icon;
            if (!_icons.TryGetValue(key, out icon))
            {
                icon = Icons.Make(Loc.Theme, _awake, slots);
                _icons[key] = icon;
            }
            return icon;
        }

        private void BuildMenu(ContextMenuStrip menu)
        {
            menu.Items.Clear();
            bool admin = WakeTimer.IsAdmin();

            _menuToggle = new ToolStripMenuItem(Loc.T("toggleOff"), null, OnToggle);
            menu.Items.Add(_menuToggle);
            menu.Items.Add(new ToolStripSeparator());

            // Order: Hold, Sleep, Awake. A clock marks groups with an active timer.
            var holdGroup = new ToolStripMenuItem(Loc.T("groupHold") + GroupMark(_awake && _holdUntil != DateTime.MinValue));
            _groupHold = holdGroup;
            _resetHold = new ToolStripMenuItem(Loc.T("reset"), null, delegate { Handle("hold:reset"); });
            holdGroup.DropDownItems.Add(_resetHold);
            holdGroup.DropDownItems.Add(new ToolStripSeparator());
            holdGroup.DropDownItems.Add(Loc.T("until"), null, delegate
            {
                OpenAbsolute(Loc.T("until"), delegate(DateTime t) { Handle("hold:until:" + t.Hour + ":" + t.Minute); });
            });
            holdGroup.DropDownItems.Add(Loc.T("forCustom"), null, delegate
            {
                OpenRelative(Loc.T("forCustom"), "hold", delegate(int minutes) { Handle("hold:" + minutes); });
            });
            holdGroup.DropDownItems.Add(new ToolStripSeparator());
            AddPresets(holdGroup, new[] { 30, 60, 120, 180, 300 }, "for",
                delegate(int minutes) { Handle("hold:" + minutes); });
            menu.Items.Add(holdGroup);

            var sleepGroup = new ToolStripMenuItem(Loc.T("groupSleep") + GroupMark(_sleepAt != DateTime.MinValue));
            _groupSleep = sleepGroup;
            _resetSleep = new ToolStripMenuItem(Loc.T("reset"), null, delegate { Handle("sleep:reset"); });
            sleepGroup.DropDownItems.Add(_resetSleep);
            sleepGroup.DropDownItems.Add(new ToolStripSeparator());
            sleepGroup.DropDownItems.Add(Loc.T("at"), null, delegate
            {
                OpenAbsolute(Loc.T("at"), delegate(DateTime t) { Handle("sleep:at:" + t.Hour + ":" + t.Minute); });
            });
            sleepGroup.DropDownItems.Add(Loc.T("after"), null, delegate
            {
                OpenRelative(Loc.T("after"), "sleep", delegate(int minutes) { Handle("sleep:" + minutes); });
            });
            sleepGroup.DropDownItems.Add(new ToolStripSeparator());
            AddPresets(sleepGroup, new[] { 30, 60, 120, 180, 300 }, "afterLabel",
                delegate(int minutes) { Handle("sleep:" + minutes); });
            menu.Items.Add(sleepGroup);

            var awakeGroup = new ToolStripMenuItem(Loc.T("groupAwake") + GroupMark(_wakeAt != DateTime.MinValue));
            _groupAwake = awakeGroup;
            _resetAwake = new ToolStripMenuItem(Loc.T("reset"), null, delegate { Handle("awake_reset"); });
            awakeGroup.DropDownItems.Add(_resetAwake);
            awakeGroup.DropDownItems.Add(new ToolStripSeparator());
            string suffix = admin ? "" : " " + Loc.T("requireAdmin");
            awakeGroup.DropDownItems.Add(Loc.T("at") + suffix, null, delegate { OpenWakeAbsolute(); });
            awakeGroup.DropDownItems.Add(Loc.T("after") + suffix, null, delegate { OpenWakeRelative(); });
            awakeGroup.DropDownItems.Add(new ToolStripSeparator());
            AddPresets(awakeGroup, new[] { 30, 60, 120, 180, 300 }, "afterLabel",
                delegate(int minutes) { SetWake(DateTime.Now.AddMinutes(minutes)); });
            foreach (ToolStripItem item in awakeGroup.DropDownItems) item.Enabled = admin;
            menu.Items.Add(awakeGroup);

            menu.Items.Add(new ToolStripSeparator());
            _menuDisplay = new ToolStripMenuItem(Loc.T("display"), null, OnDisplay);
            _menuDisplay.CheckOnClick = true;
            _menuDisplay.Checked = _displayOn;
            menu.Items.Add(_menuDisplay);
            _menuTheme = new ToolStripMenuItem(Loc.Theme == "mono" ? Loc.T("themeNext") : Loc.T("theme"), null, OnTheme);
            menu.Items.Add(_menuTheme);
            _menuLang = new ToolStripMenuItem(Loc.T("lang"), null, OnLang);
            menu.Items.Add(_menuLang);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Loc.T("sleep"), null, delegate { Handle("sleep:now"); });
            menu.Items.Add(Loc.T("exit"), null, delegate { _wantExit = true; });
        }

        private static string GroupMark(bool active)
        {
            return active ? " 🕒" : "";
        }

        private static string DurationLabel(int minutes, string formatKey)
        {
            string span = minutes < 60 ? Loc.T("m" + minutes) : Loc.T("h" + (minutes / 60));
            return Loc.T(formatKey, span);
        }

        private void AddPresets(ToolStripMenuItem group, int[] minutesList, string formatKey, Action<int> action)
        {
            foreach (int minutes in minutesList)
                group.DropDownItems.Add(DurationLabel(minutes, formatKey), null, delegate { action(minutes); });
        }

        private void OpenAbsolute(string title, Action<DateTime> apply)
        {
            using (var form = new TimePickerForm(title, Loc.T("hours"), Loc.T("minutes"),
                true, DateTime.Now, 60, false, null, true))
            {
                if (form.ShowDialog() == DialogResult.OK) apply(form.ClockTime);
            }
        }

        private void OpenRelative(string title, string name, Action<int> apply)
        {
            string flagKey = "remember_" + name;
            string valueKey = "last_" + name;
            bool remember = Loc.GetBool(flagKey, true);
            int fallback = name == "hold" ? 90 : 60;
            int initial = remember ? Loc.GetInt(valueKey, fallback) : fallback;
            using (var form = new TimePickerForm(title, Loc.T("hours"), Loc.T("minutes"),
                false, DateTime.Now, initial, true, Loc.T("remember"), remember,
                delegate(bool checkedState)
                {
                    Loc.SetBool(flagKey, checkedState);
                    if (!checkedState) Loc.SetInt(valueKey, null);
                    Loc.Save();
                }))
            {
                if (form.ShowDialog() != DialogResult.OK) return;
                if (form.RememberChecked)
                {
                    Loc.SetBool(flagKey, true);
                    Loc.SetInt(valueKey, form.DurationMinutes);
                    Loc.Save();
                }
                if (form.DurationMinutes > 0) apply(form.DurationMinutes);
            }
        }

        private void OpenWakeAbsolute()
        {
            OpenAbsolute(Loc.T("at"), delegate(DateTime t)
            {
                string error;
                if (WakeTimer.Set(t, out error)) SetWakeTimer(t);
                else Console.Error.WriteLine(error);
            });
        }

        private void OpenWakeRelative()
        {
            OpenRelative(Loc.T("after"), "wake", delegate(int minutes)
            {
                DateTime t = DateTime.Now.AddMinutes(minutes);
                string error;
                if (WakeTimer.Set(t, out error)) SetWakeTimer(t);
                else Console.Error.WriteLine(error);
            });
        }

        private void SetWake(DateTime t)
        {
            string error;
            if (WakeTimer.Set(t, out error)) SetWakeTimer(t);
        }

        private void UpdateUI()
        {
            _icon.Icon = GetIcon();
            _icon.Text = TooltipText();
            if (_menuToggle != null)
                _menuToggle.Text = (_awake || TimerCount() > 0) ? Loc.T("toggleOn") : Loc.T("toggleOff");
            if (_groupHold != null) _groupHold.Text = Loc.T("groupHold") + GroupMark(_awake && _holdUntil != DateTime.MinValue);
            if (_groupSleep != null) _groupSleep.Text = Loc.T("groupSleep") + GroupMark(_sleepAt != DateTime.MinValue);
            if (_groupAwake != null) _groupAwake.Text = Loc.T("groupAwake") + GroupMark(_wakeAt != DateTime.MinValue);
            if (_menuTheme != null)
                _menuTheme.Text = Loc.Theme == "mono" ? Loc.T("themeNext") : Loc.T("theme");
            if (_menuLang != null)
                _menuLang.Text = Loc.T("lang");
            if (_resetAwake != null) _resetAwake.Enabled = _wakeAt != DateTime.MinValue;
            if (_resetHold != null) _resetHold.Enabled = _awake && _holdUntil != DateTime.MinValue;
            if (_resetSleep != null) _resetSleep.Enabled = _sleepAt != DateTime.MinValue;
        }

        private static DateTime DropSame(DateTime existing, DateTime incoming)
        {
            return existing == incoming ? DateTime.MinValue : existing;
        }

        private string ApplyState(bool awake, DateTime holdUntil, DateTime wakeAt, DateTime sleepAt)
        {
            _awake = awake;
            _holdUntil = holdUntil;
            _wakeAt = wakeAt;
            _sleepAt = sleepAt;
            Native.SetThreadExecutionState(awake ? CurrentFlags() : Native.ES_CONTINUOUS);
            UpdateUI();
            return StatusText();
        }

        private List<string> StatusLines()
        {
            var lines = new List<string>();
            if (_awake)
                lines.Add(_holdUntil != DateTime.MinValue
                    ? Loc.T("tipHold", _holdUntil.ToString("HH:mm"))
                    : Loc.T("tipAwake"));
            if (_sleepAt != DateTime.MinValue) lines.Add(Loc.T("tipSleep", _sleepAt.ToString("HH:mm")));
            if (_wakeAt != DateTime.MinValue) lines.Add(Loc.T("tipWake", _wakeAt.ToString("HH:mm")));
            if (lines.Count == 0) lines.Add(Loc.T("tipOff"));
            return lines;
        }

        private string StatusText()
        {
            if (!_awake && TimerCount() == 0)
                return "\n" + Loc.T("statusOffLine");

            // On: header, blank line, then one aligned line per active timer.
            var lines = new List<string>();
            if (_awake)
                lines.Add(_holdUntil != DateTime.MinValue
                    ? Loc.T("tipHold", _holdUntil.ToString("HH:mm"))
                    : Loc.T("tipAwake"));
            if (_sleepAt != DateTime.MinValue) lines.Add(Loc.T("tipSleep", _sleepAt.ToString("HH:mm")));
            if (_wakeAt != DateTime.MinValue) lines.Add(Loc.T("tipWake", _wakeAt.ToString("HH:mm")));

            var formatted = new List<string>();
            foreach (string line in lines)
            {
                int lastSpace = line.LastIndexOf(' ');
                bool hasTime = lastSpace > 0 && line.Substring(lastSpace + 1).Contains(":");
                string label = hasTime ? line.Substring(0, lastSpace) : line;
                string time = hasTime ? line.Substring(lastSpace + 1) : "";
                formatted.Add("  " + (hasTime ? label.PadRight(16) + time : label));
            }
            return "\n" + Loc.T("statusOnLine") + "\n\n" + string.Join("\n", formatted.ToArray());
        }

        private string TooltipText()
        {
            string text = "pcoffee ☕\n\n" + string.Join("\n", StatusLines().ToArray());
            return text.Length > 63 ? text.Substring(0, 63) : text;
        }

        private void OnIconClick(object sender, EventArgs e)
        {
            if (TimerCount() > 0) ApplyState(false, DateTime.MinValue, _wakeAt, DateTime.MinValue);
            else OnToggle(null, EventArgs.Empty);
        }

        private void OnToggle(object sender, EventArgs e)
        {
            if (_awake || TimerCount() > 0)
                ApplyState(false, DateTime.MinValue, _wakeAt, DateTime.MinValue);
            else
                ApplyState(true, DateTime.MinValue, _wakeAt, DateTime.MinValue);
        }

        private void OnDisplay(object sender, EventArgs e)
        {
            _displayOn = _menuDisplay.Checked;
            if (_awake) Native.SetThreadExecutionState(CurrentFlags());
            UpdateUI();
        }

        private void OnTheme(object sender, EventArgs e)
        {
            Loc.Theme = Loc.Theme == "mono" ? "color" : "mono";
            Loc.Save();
            UpdateUI();
        }

        private void OnLang(object sender, EventArgs e)
        {
            Loc.Lang = Loc.Lang == "ru" ? "en" : "ru";
            Loc.Save();
            BuildMenu(_icon.ContextMenuStrip);
            UpdateUI();
        }

        private uint CurrentFlags()
        {
            uint flags = Native.ES_CONTINUOUS | Native.ES_SYSTEM_REQUIRED;
            if (_displayOn) flags |= Native.ES_DISPLAY_REQUIRED;
            return flags;
        }

        private void HoldLoop()
        {
            while (true)
            {
                DateTime now = DateTime.Now;
                if (_sleepAt != DateTime.MinValue && now >= _sleepAt)
                {
                    ApplyState(false, DateTime.MinValue, DateTime.MinValue, DateTime.MinValue);
                    Native.SetSuspendState(false, true, false);
                }
                else if (_awake && _holdUntil != DateTime.MinValue && now >= _holdUntil)
                {
                    ApplyState(false, DateTime.MinValue, _wakeAt, _sleepAt);
                }
                else if (_awake)
                {
                    Native.SetThreadExecutionState(CurrentFlags());
                }
                Thread.Sleep(1000);
            }
        }

        private static bool TryClock(string text, out DateTime target)
        {
            target = DateTime.MinValue;
            string[] p = text.Split('.', '-', ':');
            int hour, minute;
            if (p.Length < 2 || !int.TryParse(p[0], out hour) || hour < 0 || hour > 23 ||
                !int.TryParse(p[1], out minute) || minute < 0 || minute > 59)
                return false;
            target = DateTime.Today.AddHours(hour).AddMinutes(minute);
            if (target <= DateTime.Now) target = target.AddDays(1);
            return true;
        }

        // Parse "60" (relative minutes) or "22:50" / "22.50" / "22-50" (absolute clock time).
        private static bool TryTime(string text, out bool absolute, out int minutes, out DateTime clock)
        {
            absolute = false; minutes = 0; clock = DateTime.MinValue;
            if (text.IndexOfAny(new[] { '.', '-', ':' }) >= 0)
            {
                if (!TryClock(text, out clock)) return false;
                absolute = true;
                return true;
            }
            return int.TryParse(text, out minutes) && minutes > 0;
        }

        private string Handle(string command)
        {
            string[] parts = command.Split(':');
            string verb = parts[0].ToLowerInvariant();
            DateTime target;
            switch (verb)
            {
                case "hold":
                    if (parts.Length > 1)
                    {
                        string sub = parts[1].ToLowerInvariant();
                        if (sub == "reset" || sub == "release")
                            return ApplyState(false, DateTime.MinValue, _wakeAt, _sleepAt);
                        return HandleTimed("hold", command);
                    }
                    return ApplyState(true, DateTime.MinValue, _wakeAt, _sleepAt);
                case "on":
                    return ApplyState(true, DateTime.MinValue, _wakeAt, _sleepAt);
                case "release":
                case "off":
                case "reset":
                    WakeTimer.Clear();
                    return ApplyState(false, DateTime.MinValue, DateTime.MinValue, DateTime.MinValue);
                case "awake_reset":
                    WakeTimer.Clear();
                    return ApplyState(_awake, _holdUntil, DateTime.MinValue, _sleepAt);
                case "awake_set":
                    if (parts.Length < 3 || !TryClock(parts[1] + ":" + parts[2], out target))
                        return Loc.T("errSchedule");
                    return SetWakeTimer(target);
                case "hold_reset":
                case "hold_release":
                    return ApplyState(false, DateTime.MinValue, _wakeAt, _sleepAt);
                case "sleep_reset":
                    return ApplyState(_awake, _holdUntil, _wakeAt, DateTime.MinValue);
                case "sleep_now":
                    Native.SetSuspendState(false, true, false);
                    return StatusText();
                case "sleep":
                    if (parts.Length > 1)
                    {
                        string sub = parts[1].ToLowerInvariant();
                        if (sub == "reset")
                            return ApplyState(_awake, _holdUntil, _wakeAt, DateTime.MinValue);
                        if (sub == "now")
                        {
                            Native.SetSuspendState(false, true, false);
                            return StatusText();
                        }
                        return HandleTimed("sleep", command);
                    }
                    return Loc.T("errSleepAfter");
                case "display":
                    if (parts.Length > 1)
                    {
                        _displayOn = parts[1] == "on";
                        _menuDisplay.Checked = _displayOn;
                        if (_awake) Native.SetThreadExecutionState(CurrentFlags());
                    }
                    return Loc.T(_displayOn ? "displayOn" : "displayOff");
                case "lang":
                    if (parts.Length < 2 || !Loc.HasLang(parts[1])) return Loc.T("errLang");
                    Loc.Lang = parts[1];
                    Loc.Save();
                    BuildMenu(_icon.ContextMenuStrip);
                    UpdateUI();
                    return Loc.T("langSet");
                case "theme":
                    if (parts.Length < 2 || (parts[1] != "color" && parts[1] != "mono"))
                        return Loc.T("errTheme");
                    Loc.Theme = parts[1];
                    Loc.Save();
                    UpdateUI();
                    return Loc.T("themeSet") + ": " + Loc.Theme;
                case "status": return StatusText();
                case "exit": _wantExit = true; return Loc.T("bye");
                default: return Loc.T("errUnknown", verb);
            }
        }

        // New timer wins: cancel any existing timer whose window overlaps it.
        private string SetHoldTimer(DateTime until)
        {
            DateTime sleep = (_sleepAt == DateTime.MinValue || _sleepAt > until) ? _sleepAt : DateTime.MinValue;
            DateTime wake = _wakeAt;
            if (_wakeAt != DateTime.MinValue && _wakeAt >= until)
            {
                wake = DateTime.MinValue;
                WakeTimer.Clear();
            }
            return ApplyState(true, until, wake, sleep);
        }

        private string SetSleepTimer(DateTime at)
        {
            bool keepHold = _awake && _holdUntil != DateTime.MinValue && at > _holdUntil;
            DateTime wake = _wakeAt;
            if (_wakeAt != DateTime.MinValue && _wakeAt < at)
            {
                wake = DateTime.MinValue;
                WakeTimer.Clear();
            }
            return ApplyState(keepHold, keepHold ? _holdUntil : DateTime.MinValue, wake, at);
        }

        private string SetWakeTimer(DateTime at)
        {
            bool keepHold = _awake && _holdUntil != DateTime.MinValue && _holdUntil > at;
            DateTime sleep = (_sleepAt == DateTime.MinValue || _sleepAt < at) ? _sleepAt : DateTime.MinValue;
            return ApplyState(keepHold, keepHold ? _holdUntil : DateTime.MinValue, at, sleep);
        }

        private string HandleTimed(string verb, string command)
        {
            // Normalize: "hold 90" -> "hold:for:90", "sleep 22.50" -> "sleep:at:22.50",
            // "sleep after 60" -> "sleep:after:60", "hold until 22.50" -> "hold:until:22.50".
            int first = command.IndexOf(':');
            int second = first >= 0 ? command.IndexOf(':', first + 1) : -1;
            string value = second >= 0 ? command.Substring(second + 1)
                         : (first >= 0 ? command.Substring(first + 1) : "");
            bool absolute;
            int minutes;
            DateTime clock;
            if (!TryTime(value, out absolute, out minutes, out clock))
                return verb == "sleep" ? Loc.T("errSleepAfter") : Loc.T("errMinutes");

            if (verb == "hold")
                return SetHoldTimer(absolute ? clock : DateTime.Now.AddMinutes(minutes));
            return SetSleepTimer(absolute ? clock : DateTime.Now.AddMinutes(minutes));
        }

        private void PipeLoop()
        {
            while (true)
            {
                NamedPipeServerStream server;
                try
                {
                    server = new NamedPipeServerStream(
                        _pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None);
                }
                catch (IOException)
                {
                    _wantExit = true;
                    return;
                }
                using (server)
                {
                    try
                    {
                        server.WaitForConnection();
                        using (var reader = new StreamReader(server, Encoding.UTF8, false, 256, true))
                        using (var writer = new StreamWriter(server, new UTF8Encoding(false), 256, true))
                        {
                            string command = reader.ReadLine() ?? "";
                            string reply = Handle(command);
                            writer.WriteLine(reply);
                            writer.Flush();
                        }
                    }
                    catch (IOException) { }
                }
                if (_wantExit) return;
            }
        }
    }
}
