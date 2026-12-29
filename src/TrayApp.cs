using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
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
        private readonly Control _ui;
        private readonly AutoResetEvent _stateChanged = new AutoResetEvent(false);
        private readonly AutoResetEvent _flagsApplied = new AutoResetEvent(false);
        private readonly bool _isAdmin;

        private ToolStripMenuItem _menuToggle;
        private ToolStripMenuItem _menuDisplay;
        private ToolStripMenuItem _menuTheme;
        private ToolStripMenuItem _menuLang;
        private ToolStripMenuItem _menuAutostart;
        private ToolStripMenuItem _powerHibernate, _powerShutdown, _powerRestart;
        private ToolStripMenuItem _resetAwake, _resetHold, _resetSleep;
        private ToolStripMenuItem _groupHold, _groupSleep, _groupAwake, _groupLeases;
        private readonly PowerConfirm _powerConfirm = new PowerConfirm();
        private bool _suppressPowerClose;
        private bool _suppressLeasesClose;
        private const int WatchPollMs = 60000;

        private volatile bool _awake;
        private volatile bool _displayOn;
        private DateTime _holdUntil = DateTime.MinValue;
        private DateTime _wakeAt = DateTime.MinValue;
        private DateTime _sleepAt = DateTime.MinValue;
        private readonly LeaseRegistry _leases = new LeaseRegistry();
        private List<string> _watchedPaths = new List<string>();
        private DateTime _lastWatchSync = DateTime.MinValue;
        private volatile bool _wantExit;

        public TrayContext(string pipeName)
        {
            _pipeName = pipeName;
            _isAdmin = WakeTimer.IsAdmin();
            _watchedPaths = Loc.GetWatchedPaths();
            _ui = new Control();
            ForceHandle(_ui);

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
            SyncWatched(DateTime.Now, true);

            _exitTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _exitTimer.Tick += delegate
            {
                if (!_wantExit) return;
                _exitTimer.Stop();
                _icon.Visible = false;
                _icon.Dispose();
                foreach (Icon icon in _icons.Values) icon.Dispose();
                _icons.Clear();
                _ui.Dispose();
                ExitThread();
            };
            _exitTimer.Start();

            new Thread(PipeLoop) { IsBackground = true }.Start();
            new Thread(HoldLoop) { IsBackground = true }.Start();
        }

        private static void ForceHandle(Control control)
        {
            if (control.Handle == IntPtr.Zero)
                throw new InvalidOperationException("UI handle was not created.");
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

        private bool LeaseActive(DateTime now)
        {
            return _leases.AnyActive(now);
        }

        private bool CombinedAwake(DateTime now)
        {
            return _awake || LeaseActive(now);
        }

        private Icon GetIcon()
        {
            bool[] slots = ActiveSlots();
            DateTime now = DateTime.Now;
            bool awake = CombinedAwake(now);
            bool locked = LeaseActive(now);
            string key = Loc.Theme + ":" + (awake ? "1" : "0") + ":" +
                         (slots[0] ? "1" : "0") + (slots[1] ? "1" : "0") + (slots[2] ? "1" : "0") +
                         ":" + (locked ? "1" : "0");
            Icon icon;
            if (!_icons.TryGetValue(key, out icon))
            {
                icon = Icons.Make(Loc.Theme, awake, slots, locked);
                _icons[key] = icon;
            }
            return icon;
        }

        private static string GroupTitle(string key, bool active)
        {
            return Loc.T(key) + (active ? " 🕒" : "");
        }

        private static string DurationLabel(int minutes, string formatKey)
        {
            string span = minutes < 60 ? Loc.T("m" + minutes) : Loc.T("h" + (minutes / 60));
            return Loc.T(formatKey, span);
        }

        private static void AddPresets(ToolStripMenuItem group, int[] minutesList, string formatKey, Action<int> action)
        {
            foreach (int minutes in minutesList)
                group.DropDownItems.Add(DurationLabel(minutes, formatKey), null, delegate { action(minutes); });
        }

        private void BuildMenu(ContextMenuStrip menu)
        {
            while (menu.Items.Count > 0)
            {
                ToolStripItem old = menu.Items[0];
                menu.Items.RemoveAt(0);
                old.Dispose();
            }

            _menuToggle = new ToolStripMenuItem(Loc.T("toggleOff"), null, OnToggle);
            menu.Items.Add(_menuToggle);
            menu.Items.Add(new ToolStripSeparator());

            // Order: Hold, Sleep, Awake. A clock marks groups with an active timer.
            var holdGroup = new ToolStripMenuItem(GroupTitle("groupHold", _awake && _holdUntil != DateTime.MinValue));
            _groupHold = holdGroup;
            _resetHold = new ToolStripMenuItem(Loc.T("reset"), null, delegate { Handle("hold:reset"); });
            holdGroup.DropDownItems.Add(_resetHold);
            holdGroup.DropDownItems.Add(new ToolStripSeparator());
            holdGroup.DropDownItems.Add(Loc.T("when"), null, delegate
            {
                OpenPicker(Loc.T("pickerTitleHold"), "hold", "hold");
            });
            holdGroup.DropDownItems.Add(new ToolStripSeparator());
            AddPresets(holdGroup, new[] { 30, 60, 120, 180, 300 }, "for",
                delegate(int minutes) { Handle("hold:" + minutes); });
            menu.Items.Add(holdGroup);

            var sleepGroup = new ToolStripMenuItem(GroupTitle("groupSleep", _sleepAt != DateTime.MinValue));
            _groupSleep = sleepGroup;
            _resetSleep = new ToolStripMenuItem(Loc.T("reset"), null, delegate { Handle("sleep:reset"); });
            sleepGroup.DropDownItems.Add(_resetSleep);
            sleepGroup.DropDownItems.Add(new ToolStripSeparator());
            sleepGroup.DropDownItems.Add(Loc.T("when"), null, delegate
            {
                OpenPicker(Loc.T("pickerTitleSleep"), "sleep", "sleep");
            });
            sleepGroup.DropDownItems.Add(new ToolStripSeparator());
            AddPresets(sleepGroup, new[] { 30, 60, 120, 180, 300 }, "afterLabel",
                delegate(int minutes) { Handle("sleep:" + minutes); });
            menu.Items.Add(sleepGroup);

            var awakeGroup = new ToolStripMenuItem(GroupTitle("groupAwake", _wakeAt != DateTime.MinValue));
            _groupAwake = awakeGroup;
            _resetAwake = new ToolStripMenuItem(Loc.T("reset"), null, delegate { Handle("awake_reset"); });
            awakeGroup.DropDownItems.Add(_resetAwake);
            awakeGroup.DropDownItems.Add(new ToolStripSeparator());
            string suffix = _isAdmin ? "" : " " + Loc.T("requireAdmin");
            awakeGroup.DropDownItems.Add(Loc.T("when") + suffix, null, delegate { OpenPicker(Loc.T("pickerTitleAwake"), "awake", "awake"); });
            awakeGroup.DropDownItems.Add(new ToolStripSeparator());
            AddPresets(awakeGroup, new[] { 30, 60, 120, 180, 300 }, "afterLabel",
                delegate(int minutes) { ApplyWakeTime(DateTime.Now.AddMinutes(minutes)); });
            foreach (ToolStripItem item in awakeGroup.DropDownItems)
                if (item is ToolStripMenuItem) item.Enabled = _isAdmin;
            menu.Items.Add(awakeGroup);

            var leasesGroup = new ToolStripMenuItem(Loc.T("groupLeases"));
            _groupLeases = leasesGroup;
            leasesGroup.DropDown.Opening += delegate { PopulateLeasesMenu(leasesGroup); };
            leasesGroup.DropDown.ItemClicked += delegate(object sender, ToolStripItemClickedEventArgs e)
            {
                var clicked = e.ClickedItem as ToolStripMenuItem;
                if (clicked != null && (clicked.Tag as string) == "leaseMode") _suppressLeasesClose = true;
            };
            leasesGroup.DropDown.Closing += OnLeasesMenuClosing;
            leasesGroup.DropDown.Closed += delegate { _suppressLeasesClose = false; };
            PopulateLeasesMenu(leasesGroup);
            menu.Items.Add(leasesGroup);

            menu.Items.Add(new ToolStripSeparator());
            _menuDisplay = new ToolStripMenuItem(Loc.T("display"), null, OnDisplay);
            _menuDisplay.CheckOnClick = true;
            _menuDisplay.Checked = _displayOn;
            menu.Items.Add(_menuDisplay);
            menu.Items.Add(new ToolStripMenuItem(Loc.T("turnOffDisplay"), null, delegate { Native.TurnOffDisplay(); }));
            menu.Items.Add(new ToolStripSeparator());
            _menuTheme = new ToolStripMenuItem(Loc.Theme == "mono" ? Loc.T("themeNext") : Loc.T("theme"), null, OnTheme);
            menu.Items.Add(_menuTheme);
            _menuLang = new ToolStripMenuItem(Loc.T("lang"), null, OnLang);
            menu.Items.Add(_menuLang);
            menu.Items.Add(new ToolStripSeparator());
            _menuAutostart = new ToolStripMenuItem(Loc.T("autostart"), null, OnAutostart);
            _menuAutostart.CheckOnClick = true;
            _menuAutostart.Checked = Autostart.IsEnabled();
            menu.Items.Add(_menuAutostart);
            var powerGroup = new ToolStripMenuItem(Loc.T("groupPower"));
            powerGroup.DropDownItems.Add(Loc.T("sleep"), null, delegate { Handle("sleep:now"); });
            powerGroup.DropDownItems.Add(new ToolStripSeparator());
            _powerHibernate = CreatePowerItem("hibernateItem", delegate { Native.SetSuspendState(true, true, false); });
            _powerShutdown = CreatePowerItem("shutdownItem", delegate { Process.Start("shutdown.exe", "/s /t 0"); });
            _powerRestart = CreatePowerItem("restartItem", delegate { Process.Start("shutdown.exe", "/r /t 0"); });
            powerGroup.DropDownItems.Add(_powerHibernate);
            powerGroup.DropDownItems.Add(_powerShutdown);
            powerGroup.DropDownItems.Add(_powerRestart);
            powerGroup.DropDown.ItemClicked += delegate(object sender, ToolStripItemClickedEventArgs e)
            {
                ToolStripMenuItem item = e.ClickedItem as ToolStripMenuItem;
                string id = item == null ? null : item.Tag as string;
                if (id != null && _powerConfirm.Armed != id) _suppressPowerClose = true;
            };
            powerGroup.DropDown.Opening += delegate { ResetPowerItems(); };
            powerGroup.DropDown.Closing += OnPowerMenuClosing;
            powerGroup.DropDown.Closed += delegate { PostToUi(ResetPowerItems); };
            menu.Items.Add(powerGroup);
            var aboutItem = new ToolStripMenuItem(Loc.T("about", Program.VersionNumber()), null, delegate
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = Program.Homepage,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Loc.T("err", ex.Message), "pcoffee", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            });
            aboutItem.ForeColor = Color.FromArgb(128, 105, 87);
            menu.Items.Add(aboutItem);
            menu.Items.Add(Loc.T("exit"), null, delegate { _wantExit = true; });
        }

        private static string PowerLabel(string labelKey, bool armed)
        {
            return Loc.T(labelKey) + " " + Loc.T(armed ? "lockOpen" : "lockClosed");
        }

        private ToolStripMenuItem CreatePowerItem(string labelKey, Action action)
        {
            var item = new ToolStripMenuItem(PowerLabel(labelKey, false));
            item.Tag = labelKey;
            item.Click += delegate
            {
                if (!_powerConfirm.Click(labelKey))
                {
                    UpdatePowerLabels();
                    return;
                }
                UpdatePowerLabels();
                action();
            };
            return item;
        }

        private void UpdatePowerLabels()
        {
            foreach (ToolStripMenuItem item in new[] { _powerHibernate, _powerShutdown, _powerRestart })
            {
                if (item == null) continue;
                string labelKey = (string)item.Tag;
                item.Text = PowerLabel(labelKey, _powerConfirm.Armed == labelKey);
            }
        }

        private void ResetPowerItems()
        {
            _powerConfirm.Reset();
            _suppressPowerClose = false;
            UpdatePowerLabels();
        }

        private void OnPowerMenuClosing(object sender, ToolStripDropDownClosingEventArgs e)
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && _suppressPowerClose)
            {
                e.Cancel = true;
                _suppressPowerClose = false;
            }
        }

        private void OnLeasesMenuClosing(object sender, ToolStripDropDownClosingEventArgs e)
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked && _suppressLeasesClose)
            {
                e.Cancel = true;
                _suppressLeasesClose = false;
            }
        }

        private static string ModeLabel(string mode)
        {
            if (LeaseSleepRules.ParseMode(mode) == LeaseSleepMode.Soon)
                return Loc.T("leaseModeSoon");
            return Loc.T("leaseModeProlongTime",
                SystemSleepTimeout.FormatSeconds(SystemSleepTimeout.ReadSeconds()));
        }

        private void OpenPicker(string title, string timerKey, string verb)
        {
            string valueKey = "last_" + timerKey;
            int fallback = timerKey == "hold" ? 90 : 60;
            int initial = Loc.GetInt(valueKey, fallback);
            if (initial <= 0 || initial > 1440) initial = fallback;
            using (var form = new TimePickerForm(title, DateTime.Now, initial))
            {
                if (form.ShowDialog() != DialogResult.OK) return;
                if (form.IsRelative)
                {
                    int minutes = form.DurationMinutes;
                    if (minutes <= 0) return;
                    Loc.SetInt(valueKey, minutes);
                    Loc.Save();
                    if (verb == "awake") ApplyWakeTime(DateTime.Now.AddMinutes(minutes));
                    else Handle(verb + ":" + minutes);
                }
                else
                {
                    DateTime target = form.ClockTime;
                    if (verb == "awake") ApplyWakeTime(target);
                    else Handle(verb + ":at:" + target.Hour + ":" + target.Minute);
                }
            }
        }

        private void ApplyWakeTime(DateTime t)
        {
            t = TimeSpec.TruncateToMinute(t);
            string error;
            if (WakeTimer.Set(t, out error)) SetWakeTimer(t);
            else MessageBox.Show(error, "pcoffee", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string LeaseMenuText(Lease lease)
        {
            if (lease.Kind == LeaseKind.Watched)
            {
                string path = lease.Id.StartsWith(WatchedPrograms.LeasePrefix, StringComparison.OrdinalIgnoreCase)
                    ? lease.Id.Substring(WatchedPrograms.LeasePrefix.Length)
                    : lease.Id;
                return Loc.T("watchedRunningItem", Path.GetFileName(path));
            }
            string label = Loc.T("tipLease", lease.Id);
            if (lease.HasExpiry) return Loc.T("leaseLineWithTime", label, lease.ExpiresAt.ToString("HH:mm"));
            return label;
        }

        private void PopulateLeasesMenu(ToolStripMenuItem group)
        {
            while (group.DropDownItems.Count > 0)
            {
                ToolStripItem old = group.DropDownItems[0];
                group.DropDownItems.RemoveAt(0);
                old.Dispose();
            }
            DateTime now = DateTime.Now;
            List<Lease> active = _leases.Active(now);
            bool hasExplicit = false;
            foreach (Lease lease in active)
            {
                if (lease.Kind == LeaseKind.Watched) continue;
                hasExplicit = true;
                var line = new ToolStripMenuItem(LeaseMenuText(lease));
                line.Enabled = false;
                group.DropDownItems.Add(line);
            }
            List<WatchedStatus> watched = WatchedPrograms.Check(_watchedPaths);
            foreach (WatchedStatus status in watched)
            {
                var line = new ToolStripMenuItem(Loc.T(status.Running ? "watchedRunningItem" : "watchedNotRunningItem",
                    status.Name));
                line.Enabled = false;
                group.DropDownItems.Add(line);
            }
            if (!hasExplicit && watched.Count == 0)
            {
                var empty = new ToolStripMenuItem(Loc.T("leasesEmpty"));
                empty.Enabled = false;
                group.DropDownItems.Add(empty);
            }
            if (_watchedPaths.Count > 0)
                group.DropDownItems.Add(Loc.T("watchedClearAll"), null,
                    delegate { ApplyWatchedPaths(new List<string>()); });
            group.DropDownItems.Add(new ToolStripSeparator());
            group.DropDownItems.Add(Loc.T("watchedPrograms"), null, delegate { OpenWatchedPrograms(); });
            var modeItem = new ToolStripMenuItem(Loc.T("sleepAfterWork", ModeLabel(Loc.LeaseSleepMode)));
            modeItem.Tag = "leaseMode";
            modeItem.Click += delegate
            {
                LeaseSleepMode next = LeaseSleepRules.ToggleMode(LeaseSleepRules.ParseMode(Loc.LeaseSleepMode));
                Loc.LeaseSleepMode = LeaseSleepRules.ModeToken(next);
                Loc.Save();
                modeItem.Text = Loc.T("sleepAfterWork", ModeLabel(Loc.LeaseSleepMode));
                UpdateUI();
            };
            group.DropDownItems.Add(modeItem);
        }

        private void OpenWatchedPrograms()
        {
            using (var form = new WatchedProgramsForm(_watchedPaths))
            {
                if (form.ShowDialog() != DialogResult.OK) return;
                ApplyWatchedPaths(form.Paths);
            }
        }

        private void ApplyWatchedPaths(List<string> paths)
        {
            var next = new List<string>();
            if (paths != null)
                foreach (string path in paths) next = WatchedPrograms.AddPath(next, path);
            foreach (string oldPath in _watchedPaths)
            {
                bool kept = false;
                foreach (string newPath in next)
                    if (string.Equals(newPath, oldPath, StringComparison.OrdinalIgnoreCase)) { kept = true; break; }
                if (!kept) _leases.Release(WatchedPrograms.LeaseId(oldPath));
            }
            _watchedPaths = next;
            Loc.SetWatchedPaths(next);
            Loc.Save();
            _lastWatchSync = DateTime.MinValue;
            SyncWatched(DateTime.Now, true);
            LeaseStateChanged(DateTime.Now);
        }

        private void AdjustSleepForLeases(DateTime now)
        {
            if (_sleepAt == DateTime.MinValue) return;
            if (_leases.AnyActive(now)) return;
            LeaseSleepMode mode = LeaseSleepRules.ParseMode(Loc.LeaseSleepMode);
            TimeSpan prolong = mode == LeaseSleepMode.Prolong
                ? TimeSpan.FromSeconds(SystemSleepTimeout.ReadSeconds())
                : TimeSpan.Zero;
            DateTime adjusted = LeaseSleepRules.AdjustAfterLeasesEnd(_sleepAt, prolong, mode, now);
            if (adjusted != _sleepAt) _sleepAt = adjusted;
        }

        private void LeaseStateChanged(DateTime now)
        {
            AdjustSleepForLeases(now);
            _stateChanged.Set();
            UpdateUI();
        }

        private void SyncWatched(DateTime now, bool force)
        {
            if (!force && (now - _lastWatchSync).TotalMilliseconds < WatchPollMs) return;
            _lastWatchSync = now;
            bool changed = false;
            List<WatchedStatus> statuses = WatchedPrograms.Check(_watchedPaths);
            foreach (WatchedStatus status in statuses)
            {
                string leaseId = WatchedPrograms.LeaseId(status.Path);
                if (status.Running)
                {
                    if (!_leases.Contains(leaseId))
                    {
                        _leases.Hold(leaseId, 0, status.Name, now, LeaseKind.Watched);
                        changed = true;
                    }
                }
                else if (_leases.Contains(leaseId))
                {
                    _leases.Release(leaseId);
                    changed = true;
                }
            }
            if (changed) LeaseStateChanged(now);
        }

        private string LeaseStatusText()
        {
            DateTime now = DateTime.Now;
            bool manual = _awake;
            List<Lease> active = _leases.Active(now);
            bool combined = manual || active.Count > 0;
            var sb = new StringBuilder();
            sb.Append('\n').Append(Loc.T("leaseManualLine",
                Loc.T(manual ? "leaseStateOn" : "leaseStateOff")));
            if (active.Count == 0)
                sb.Append('\n').Append("  ").Append(Loc.T("leasesEmpty"));
            else
            {
                foreach (Lease lease in active)
                {
                    string label = lease.Kind == LeaseKind.Watched
                        ? Loc.T("tipWatch", Path.GetFileName(lease.Id.StartsWith(WatchedPrograms.LeasePrefix,
                            StringComparison.OrdinalIgnoreCase)
                            ? lease.Id.Substring(WatchedPrograms.LeasePrefix.Length) : lease.Id))
                        : Loc.T("tipLease", lease.Id);
                    string time = lease.HasExpiry ? "  " + lease.ExpiresAt.ToString("HH:mm") : "";
                    sb.Append('\n').Append("  ").Append(label).Append(time);
                }
            }
            sb.Append('\n').Append(Loc.T("leaseCombinedLine",
                Loc.T(combined ? "leaseStateOn" : "leaseStateOff")));
            return sb.ToString();
        }

        private void UpdateUI()
        {
            _icon.Icon = GetIcon();
            _icon.Text = TooltipText();
            if (_menuToggle != null)
                _menuToggle.Text = (_awake || LeaseActive(DateTime.Now) || TimerCount() > 0)
                    ? Loc.T("toggleOn") : Loc.T("toggleOff");
            if (_groupHold != null)
                _groupHold.Text = GroupTitle("groupHold", _awake && _holdUntil != DateTime.MinValue);
            if (_groupSleep != null)
                _groupSleep.Text = GroupTitle("groupSleep", _sleepAt != DateTime.MinValue);
            if (_groupAwake != null)
                _groupAwake.Text = GroupTitle("groupAwake", _wakeAt != DateTime.MinValue);
            if (_groupLeases != null)
            {
                int leaseCount = _leases.Active(DateTime.Now).Count;
                _groupLeases.Text = leaseCount > 0 ? Loc.T("groupLeasesCount", leaseCount) : Loc.T("groupLeases");
            }
            if (_menuTheme != null)
                _menuTheme.Text = Loc.Theme == "mono" ? Loc.T("themeNext") : Loc.T("theme");
            if (_menuLang != null)
                _menuLang.Text = Loc.T("lang");
            if (_resetAwake != null) _resetAwake.Enabled = _isAdmin && _wakeAt != DateTime.MinValue;
            if (_resetHold != null) _resetHold.Enabled = _awake && _holdUntil != DateTime.MinValue;
            if (_resetSleep != null) _resetSleep.Enabled = _sleepAt != DateTime.MinValue;
        }

        private string ApplyState(bool awake, DateTime holdUntil, DateTime wakeAt, DateTime sleepAt)
        {
            _awake = awake;
            _holdUntil = holdUntil;
            _wakeAt = wakeAt;
            _sleepAt = sleepAt;
            _stateChanged.Set();
            UpdateUI();
            return StatusText();
        }

        private struct TimerLine
        {
            public string Label;
            public string Time;
        }

        private static TimerLine TimedLine(string key, DateTime time)
        {
            string template = Loc.T(key, "{0}");
            int marker = template.IndexOf("{0}", StringComparison.Ordinal);
            string label = marker >= 0 ? template.Substring(0, marker).Trim() : Loc.T(key);
            return new TimerLine { Label = label, Time = time.ToString("HH:mm") };
        }

        private static TimerLine StaticLine(string key)
        {
            return new TimerLine { Label = Loc.T(key), Time = "" };
        }

        private List<TimerLine> ActiveLines()
        {
            var lines = new List<TimerLine>();
            if (_awake)
                lines.Add(_holdUntil != DateTime.MinValue ? TimedLine("tipHold", _holdUntil) : StaticLine("tipAwake"));
            if (_sleepAt != DateTime.MinValue) lines.Add(TimedLine("tipSleep", _sleepAt));
            if (_wakeAt != DateTime.MinValue) lines.Add(TimedLine("tipWake", _wakeAt));
            DateTime now = DateTime.Now;
            foreach (Lease lease in _leases.Active(now))
            {
                if (lease.Kind == LeaseKind.Watched)
                {
                    string path = lease.Id.StartsWith(WatchedPrograms.LeasePrefix, StringComparison.OrdinalIgnoreCase)
                        ? lease.Id.Substring(WatchedPrograms.LeasePrefix.Length) : lease.Id;
                    lines.Add(new TimerLine { Label = Loc.T("tipWatch", Path.GetFileName(path)), Time = "" });
                }
                else
                {
                    lines.Add(new TimerLine
                    {
                        Label = Loc.T("tipLease", lease.Id),
                        Time = lease.HasExpiry ? lease.ExpiresAt.ToString("HH:mm") : ""
                    });
                }
            }
            return lines;
        }

        private string StatusText()
        {
            List<TimerLine> lines = ActiveLines();
            if (lines.Count == 0)
                return "\n" + Loc.T("statusOffLine");

            // On: header, blank line, then one aligned line per active timer.
            var formatted = new List<string>();
            foreach (TimerLine line in lines)
                formatted.Add("  " + (line.Time.Length == 0 ? line.Label : line.Label.PadRight(16) + line.Time));
            return "\n" + Loc.T("statusOnLine") + "\n\n" + string.Join("\n", formatted.ToArray());
        }

        private string TooltipText()
        {
            List<TimerLine> lines = ActiveLines();
            if (lines.Count == 0) lines.Add(StaticLine("tipOff"));
            var parts = new List<string>();
            foreach (TimerLine line in lines)
                parts.Add(line.Time.Length == 0 ? line.Label : line.Label + " " + line.Time);
            string text = "pcoffee ☕\n\n" + string.Join("\n", parts.ToArray());
            return text.Length > 63 ? text.Substring(0, 63) : text;
        }

        private string ReleaseLocal()
        {
            DateTime wake = _wakeAt;
            if (wake != DateTime.MinValue && WakeTimer.Clear()) wake = DateTime.MinValue;
            return ApplyState(false, DateTime.MinValue, wake, DateTime.MinValue);
        }

        private string ReleaseAll()
        {
            _leases.ReleaseAll();
            return ReleaseLocal();
        }

        private void OnIconClick(object sender, EventArgs e)
        {
            OnToggle(null, EventArgs.Empty);
        }

        private void OnToggle(object sender, EventArgs e)
        {
            TrayToggleAction action = TrayToggle.Decide(_awake, TimerCount() > 0,
                LeaseActive(DateTime.Now));
            if (action == TrayToggleAction.ReleaseLocal) ReleaseLocal();
            else if (action == TrayToggleAction.TurnOnManual)
                ApplyState(true, DateTime.MinValue, _wakeAt, DateTime.MinValue);
        }

        private void OnDisplay(object sender, EventArgs e)
        {
            _displayOn = _menuDisplay.Checked;
            _stateChanged.Set();
            UpdateUI();
        }

        private void OnTheme(object sender, EventArgs e)
        {
            Loc.Theme = Loc.Theme == "mono" ? "color" : "mono";
            Loc.Save();
            UpdateUI();
        }

        private void OnAutostart(object sender, EventArgs e)
        {
            try
            {
                if (_menuAutostart.Checked) Autostart.Enable();
                else Autostart.Disable();
            }
            catch (Exception ex)
            {
                _menuAutostart.Checked = Autostart.IsEnabled();
                MessageBox.Show(Loc.T("err", ex.Message), "pcoffee", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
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

        private void PostToUi(Action action)
        {
            try
            {
                if (_ui.IsDisposed) return;
                if (_ui.InvokeRequired) _ui.BeginInvoke(action);
                else action();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        // Every SetThreadExecutionState call lives on this one thread; the loop also
        // clears the hold immediately when _awake becomes false.
        private void HoldLoop()
        {
            while (!_wantExit)
            {
                try
                {
                    bool hold = _awake || _leases.AnyActive(DateTime.Now);
                    Native.SetThreadExecutionState(hold ? CurrentFlags() : Native.ES_CONTINUOUS);
                    _flagsApplied.Set();
                    PostToUi(CheckDueTimers);
                    _stateChanged.WaitOne(1000);
                }
                catch (ObjectDisposedException) { return; }
            }
        }

        private void CheckDueTimers()
        {
            DateTime now = DateTime.Now;
            int expired = _leases.RemoveExpired(now);
            if (expired > 0) LeaseStateChanged(now);
            SyncWatched(now, false);
            if (TimerRules.IsDue(_sleepAt, now))
            {
                if (!_leases.AnyActive(now))
                {
                    ApplyState(false, DateTime.MinValue, _wakeAt, DateTime.MinValue);
                    _flagsApplied.WaitOne(500);
                    Native.SetSuspendState(false, true, false);
                    return;
                }
            }
            if (_awake && TimerRules.IsDue(_holdUntil, now))
                ApplyState(false, DateTime.MinValue, _wakeAt, _sleepAt);
            if (TimerRules.IsDue(_wakeAt, now))
                ApplyState(_awake, _holdUntil, DateTime.MinValue, _sleepAt);
        }

        private string HandleOnUi(string command)
        {
            string reply = null;
            try
            {
                _ui.Invoke((MethodInvoker)delegate
                {
                    if (LeaseProtocol.LooksLikeJson(command))
                    {
                        DateTime now = DateTime.Now;
                        LeaseReply leaseReply = LeaseProtocol.Process(_leases, command, now, _awake);
                        if (leaseReply.Changed) LeaseStateChanged(now);
                        reply = leaseReply.Reply;
                    }
                    else
                    {
                        reply = Handle(command);
                    }
                });
            }
            catch (Exception ex)
            {
                reply = Pipe.ErrorPrefix + Loc.T("err", ex.GetBaseException().Message);
            }
            return reply ?? "";
        }

        private static string Fail(string message)
        {
            return Pipe.ErrorPrefix + message;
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
                        if (sub == "reset")
                            return ApplyState(false, DateTime.MinValue, _wakeAt, _sleepAt);
                        return HandleTimed("hold", command);
                    }
                    return ApplyState(true, DateTime.MinValue, _wakeAt, _sleepAt);
                case "release":
                    return ReleaseAll();
                case "awake_reset":
                    if (_wakeAt != DateTime.MinValue && !WakeTimer.Clear())
                        return Fail(Loc.T("errAdmin"));
                    return ApplyState(_awake, _holdUntil, DateTime.MinValue, _sleepAt);
                case "awake_set":
                    if (parts.Length < 2 ||
                        !DateTime.TryParseExact(parts[1], "yyyyMMddHHmm", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out target))
                        return Fail(Loc.T("errSchedule"));
                    return SetWakeTimer(target);
                case "hold_reset":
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
                    Native.SetSuspendState(false, true, false);
                    return StatusText();
                case "display":
                    if (parts.Length > 1)
                    {
                        string sub = parts[1].ToLowerInvariant();
                        if (sub == "hold")
                        {
                            _displayOn = true;
                            _menuDisplay.Checked = true;
                            _stateChanged.Set();
                            return Loc.T("displayOn");
                        }
                        if (sub == "release")
                        {
                            _displayOn = false;
                            _menuDisplay.Checked = false;
                            _stateChanged.Set();
                            return Loc.T("displayOff");
                        }
                        if (sub == "off")
                        {
                            Native.TurnOffDisplay();
                            return Loc.T("displayOffNow");
                        }
                    }
                    return Fail(Loc.T("errDisplay"));
                case "lang":
                    if (parts.Length < 2 || !Loc.HasLang(parts[1])) return Fail(Loc.T("errLang"));
                    Loc.Lang = parts[1];
                    Loc.Save();
                    BuildMenu(_icon.ContextMenuStrip);
                    UpdateUI();
                    return Loc.T("langSet");
                case "theme":
                    if (parts.Length < 2 || (parts[1] != "color" && parts[1] != "mono"))
                        return Fail(Loc.T("errTheme"));
                    Loc.Theme = parts[1];
                    Loc.Save();
                    UpdateUI();
                    return Loc.T("themeSet") + ": " + Loc.Theme;
                case "lease_status": return LeaseStatusText();
                case "lease_mode":
                    if (parts.Length > 1)
                    {
                        LeaseSleepMode mode;
                        if (!LeaseSleepRules.TryParseMode(parts[1], out mode))
                            return Fail(Loc.T("errLeaseMode"));
                        Loc.LeaseSleepMode = LeaseSleepRules.ModeToken(mode);
                        Loc.Save();
                        UpdateUI();
                        return Loc.T("leaseModeSet", ModeLabel(Loc.LeaseSleepMode));
                    }
                    return Loc.T("leaseModeCurrent", ModeLabel(Loc.LeaseSleepMode));
                case "status": return StatusText();
                case "tray":
                    if (parts.Length > 1 && parts[1].ToLowerInvariant() == "exit")
                    {
                        _wantExit = true;
                        return Loc.T("bye");
                    }
                    return Fail(Loc.T("errTray"));
                default: return Fail(Loc.T("errUnknown", verb));
            }
        }

        // New timer wins: cancel any existing timer whose window overlaps it.
        private string SetHoldTimer(DateTime until)
        {
            DateTime sleep = TimerRules.KeepSleepAfterHold(_sleepAt, until) ? _sleepAt : DateTime.MinValue;
            DateTime wake = _wakeAt;
            if (!TimerRules.KeepWakeAfterHold(_wakeAt, until) && WakeTimer.Clear())
                wake = DateTime.MinValue;
            return ApplyState(true, until, wake, sleep);
        }

        private string SetSleepTimer(DateTime at)
        {
            bool keepHold = _awake && TimerRules.KeepHoldAfterSleep(_holdUntil, at);
            DateTime wake = _wakeAt;
            if (!TimerRules.KeepWakeAfterSleep(_wakeAt, at) && WakeTimer.Clear())
                wake = DateTime.MinValue;
            return ApplyState(keepHold, keepHold ? _holdUntil : DateTime.MinValue, wake, at);
        }

        private string SetWakeTimer(DateTime at)
        {
            bool keepHold = _awake && TimerRules.KeepHoldAfterWake(_holdUntil, at);
            DateTime sleep = TimerRules.KeepSleepAfterWake(_sleepAt, at) ? _sleepAt : DateTime.MinValue;
            return ApplyState(keepHold, keepHold ? _holdUntil : DateTime.MinValue, at, sleep);
        }

        private string HandleTimed(string verb, string command)
        {
            int sep = command.IndexOf(':');
            if (sep < 0) return Fail(verb == "sleep" ? Loc.T("errSleepAfter") : Loc.T("errMinutes"));
            string value = command.Substring(sep + 1);
            DateTime now = DateTime.Now;
            bool absolute;
            int minutes;
            DateTime clock;
            if (!TimeSpec.TryParsePrefixed(value, now, out absolute, out minutes, out clock))
                return Fail(verb == "sleep" ? Loc.T("errSleepAfter") : Loc.T("errMinutes"));
            DateTime target = absolute ? clock : now.AddMinutes(minutes);
            return verb == "hold" ? SetHoldTimer(target) : SetSleepTimer(target);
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
                            string reply = HandleOnUi(command);
                            writer.WriteLine(reply);
                            writer.Flush();
                        }
                    }
                    catch (IOException) { }
                    catch (ObjectDisposedException) { }
                }
                if (_wantExit) return;
            }
        }
    }

    internal sealed class PowerConfirm
    {
        public string Armed { get; private set; }

        public bool Click(string id)
        {
            if (Armed == id)
            {
                Armed = null;
                return true;
            }
            Armed = id;
            return false;
        }

        public void Reset()
        {
            Armed = null;
        }
    }
}
