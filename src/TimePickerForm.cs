using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Pcoffee
{
    // Compact unified time picker: switch between relative duration and absolute clock time.
    internal sealed class TimePickerForm : Form
    {
        private static readonly Color BgColor = Color.FromArgb(32, 32, 32);
        private static readonly Color TextColor = Color.FromArgb(240, 240, 240);
        private static readonly Color MutedColor = Color.FromArgb(184, 184, 184);
        private static readonly Color InputColor = Color.FromArgb(48, 48, 48);
        private static readonly Color AccentColor = Color.FromArgb(169, 113, 69);
        private static readonly Color AccentHover = Color.FromArgb(184, 125, 80);
        private static readonly Color AccentDown = Color.FromArgb(142, 93, 58);
        private static readonly Color CancelColor = Color.FromArgb(55, 55, 55);
        private static readonly Color NeutralHover = Color.FromArgb(66, 66, 66);
        private static readonly Color NeutralDown = Color.FromArgb(38, 38, 38);

        private const int DialogWidth = 320;
        private const int MarginX = 18;
        private const int TabGap = 4;
        private const int TabHeight = 28;
        private const int FieldWidth = 64;
        private const int ColonWidth = 16;

        private readonly NumericUpDown _hours;
        private readonly NumericUpDown _minutes;
        private readonly Label _colon;
        private readonly TrackBar _slider;
        private readonly Label _preview;
        private readonly Button _modeRelative;
        private readonly Button _modeAbsolute;
        private readonly Button _stepBack;
        private readonly Button _stepForward;
        private readonly Button _ok;
        private readonly Button _cancel;
        private readonly Button[] _chipButtons;
        private readonly int[] _chipMinutes;
        private readonly CheckBox _remember;
        private Font _fieldFont;
        private Font _previewFont;
        private readonly bool _showRemember;
        private readonly DateTime _now;
        private readonly DateTime _baseTime;
        private readonly float _scale;
        private bool _relative;
        private bool _updating;
        private bool _accepted;
        private int _hourDigits;

        public bool RememberChecked { get { return _remember != null && _remember.Checked; } }
        public bool IsRelative { get { return _relative; } }

        public int DurationMinutes
        {
            get { return SnapToTen(RawTotal()); }
        }

        public DateTime ClockTime
        {
            get
            {
                int clock = ClockMinutes();
                return TimeSpec.NextClock(clock / 60, clock % 60, _now);
            }
        }

        public TimePickerForm(string title, string hourLabel, string minuteLabel,
                              bool absolute, DateTime now, int initialMinutes,
                              bool showRemember, string rememberLabel, bool rememberChecked,
                              Action<bool> onRememberChanged = null)
        {
            _now = now;
            _baseTime = NextTenMark(now);
            _relative = !absolute;
            _showRemember = showRemember;
            _updating = true;

            Text = title;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = BgColor;
            ForeColor = TextColor;

            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                _scale = screen.DpiX / 96f;

            _fieldFont = new Font(Font.FontFamily, 14f, FontStyle.Bold);
            _previewFont = new Font(Font.FontFamily, 10f, FontStyle.Regular);

            _modeRelative = MakeFlatButton(Loc.T("modeIn"), InputColor, NeutralHover, NeutralDown);
            _modeAbsolute = MakeFlatButton(Loc.T("modeAt"), InputColor, NeutralHover, NeutralDown);
            _modeRelative.Click += delegate { SetMode(true); };
            _modeAbsolute.Click += delegate { SetMode(false); };

            _hours = MakeSpin(0, _relative ? 24 : 23, 0);
            _minutes = MakeSpin(0, 59, 0);
            _hours.AccessibleName = hourLabel;
            _minutes.AccessibleName = minuteLabel;

            _colon = new Label();
            _colon.Text = ":";
            _colon.AutoSize = false;
            _colon.BackColor = BgColor;
            _colon.ForeColor = MutedColor;
            _colon.Font = _fieldFont;
            _colon.TextAlign = ContentAlignment.MiddleCenter;
            _colon.UseMnemonic = false;

            _preview = new Label();
            _preview.AutoSize = false;
            _preview.BackColor = BgColor;
            _preview.ForeColor = MutedColor;
            _preview.Font = _previewFont;
            _preview.TextAlign = ContentAlignment.MiddleCenter;
            _preview.AutoEllipsis = true;
            _preview.UseMnemonic = false;

            _slider = new TrackBar();
            _slider.AutoSize = false;
            _slider.Minimum = 0;
            _slider.Maximum = _relative ? 144 : 143;
            _slider.TickStyle = TickStyle.None;
            _slider.SmallChange = 1;
            _slider.LargeChange = 1;
            _slider.BackColor = BgColor;
            _slider.ForeColor = TextColor;
            _slider.AccessibleName = Loc.T("slider");
            _slider.ValueChanged += delegate
            {
                if (_updating) return;
                _updating = true;
                try
                {
                    if (_relative) SetRelativeFields(_slider.Value * 10);
                    else SetAbsoluteFromIndex(_slider.Value);
                }
                finally { _updating = false; }
                UpdatePreview();
            };

            _stepBack = MakeFlatButton(Loc.T("stepMinus"), InputColor, NeutralHover, NeutralDown);
            _stepForward = MakeFlatButton(Loc.T("stepPlus"), InputColor, NeutralHover, NeutralDown);
            _stepBack.Click += delegate { StepTime(-10); };
            _stepForward.Click += delegate { StepTime(10); };

            _ok = MakeFlatButton(Loc.T("ok"), AccentColor, AccentHover, AccentDown);
            _cancel = MakeFlatButton(Loc.T("cancel"), CancelColor, NeutralHover, NeutralDown);
            _ok.Click += delegate { AcceptDialog(); };
            _cancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            string[] chipKeys = { "m30", "h1", "h2", "h3" };
            int[] chipValues = { 30, 60, 120, 180 };
            _chipButtons = new Button[chipValues.Length];
            _chipMinutes = new int[chipValues.Length];
            for (int i = 0; i < chipValues.Length; i++)
            {
                int preset = chipValues[i];
                Button chip = MakeFlatButton(Loc.T(chipKeys[i]), InputColor, NeutralHover, NeutralDown);
                chip.Click += delegate { ApplyRelativeTotal(preset); };
                _chipButtons[i] = chip;
                _chipMinutes[i] = preset;
            }

            if (showRemember)
            {
                _remember = new CheckBox();
                _remember.Text = rememberLabel ?? "";
                _remember.Checked = rememberChecked;
                _remember.AutoSize = false;
                _remember.FlatStyle = FlatStyle.Flat;
                _remember.BackColor = BgColor;
                _remember.ForeColor = TextColor;
                _remember.CheckAlign = ContentAlignment.MiddleLeft;
                _remember.TextAlign = ContentAlignment.MiddleLeft;
                _remember.AutoEllipsis = true;
                _remember.UseMnemonic = false;
                if (onRememberChanged != null)
                    _remember.CheckedChanged += delegate { onRememberChanged(_remember.Checked); };
            }

            Control[] controls = new Control[]
            {
                _modeRelative, _modeAbsolute, _hours, _colon, _minutes, _preview,
                _stepBack, _slider, _stepForward, _ok, _cancel
            };
            Controls.AddRange(controls);
            for (int i = 0; i < _chipButtons.Length; i++) Controls.Add(_chipButtons[i]);
            if (_remember != null) Controls.Add(_remember);

            _modeRelative.TabIndex = 0;
            _modeAbsolute.TabIndex = 1;
            _hours.TabIndex = 2;
            _minutes.TabIndex = 3;
            _slider.TabIndex = 4;
            _stepBack.TabIndex = 5;
            _stepForward.TabIndex = 6;
            for (int i = 0; i < _chipButtons.Length; i++) _chipButtons[i].TabIndex = 7 + i;
            if (_remember != null) _remember.TabIndex = 11;
            _ok.TabIndex = 12;
            _cancel.TabIndex = 13;

            AcceptButton = _ok;
            CancelButton = _cancel;

            WireSpin(_hours);
            WireSpin(_minutes);

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };

            Shown += delegate
            {
                _hours.Focus();
                _hours.Select(0, _hours.Text.Length);
            };

            try
            {
                if (_relative)
                {
                    SetRelativeFields(SnapToTen(initialMinutes));
                }
                else
                {
                    DateTime target = _now.AddMinutes((double)initialMinutes);
                    int clock = SnapToTen(target.Hour * 60 + target.Minute) % 1440;
                    SetAbsoluteFields(clock);
                }
            }
            finally { _updating = false; }

            UpdateModeVisuals();
            UpdateLayout();
            UpdatePreview();
        }

        private static DateTime NextTenMark(DateTime now)
        {
            DateTime t = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
            int add = 10 - (t.Minute % 10);
            return t.AddMinutes(add);
        }

        private static int SnapToTen(int totalMinutes)
        {
            int clamped = Math.Max(0, Math.Min(1440, totalMinutes));
            int snapped = ((clamped + 5) / 10) * 10;
            return Math.Max(0, Math.Min(1440, snapped));
        }

        private static int ReadField(NumericUpDown spin, int min, int max)
        {
            int parsed;
            if (int.TryParse(spin.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return Math.Max(min, Math.Min(max, parsed));
            return Math.Max(min, Math.Min(max, (int)spin.Value));
        }

        private int RawTotal()
        {
            int h = ReadField(_hours, (int)_hours.Minimum, (int)_hours.Maximum);
            int m = ReadField(_minutes, 0, 59);
            return h * 60 + m;
        }

        private int ClockMinutes()
        {
            return SnapToTen(RawTotal()) % 1440;
        }

        private int SliderIndexForClock(int clockMinutes)
        {
            DateTime target = TimeSpec.NextClock(clockMinutes / 60, clockMinutes % 60, _now);
            int steps = (int)Math.Round((target - _baseTime).TotalMinutes / 10.0);
            return Math.Max(0, Math.Min(143, steps));
        }

        // Callers already hold _updating for slider/field synchronization.
        private void SetRelativeFields(int totalMinutes)
        {
            int total = Math.Max(0, Math.Min(1440, totalMinutes));
            _hours.Value = total / 60;
            _minutes.Value = total % 60;
            _slider.Value = total / 10;
        }

        private void SetAbsoluteFields(int clockMinutes)
        {
            int clock = ((clockMinutes % 1440) + 1440) % 1440;
            _hours.Value = clock / 60;
            _minutes.Value = clock % 60;
            _slider.Value = SliderIndexForClock(clock);
        }

        private void SetAbsoluteFromIndex(int index)
        {
            DateTime target = _baseTime.AddMinutes(index * 10);
            _hours.Value = target.Hour;
            _minutes.Value = target.Minute;
        }

        private void SetMode(bool relative)
        {
            if (_relative == relative) return;
            int value;
            if (relative)
            {
                DateTime target = ClockTime;
                value = (int)Math.Round((target - _now).TotalMinutes / 10.0) * 10;
                value = Math.Max(0, Math.Min(1440, value));
            }
            else
            {
                int duration = SnapToTen(RawTotal());
                DateTime target = _now.AddMinutes(duration);
                value = SnapToTen(target.Hour * 60 + target.Minute) % 1440;
            }
            _relative = relative;
            _updating = true;
            try
            {
                if (relative)
                {
                    _hours.Maximum = 24;
                    _slider.Maximum = 144;
                    SetRelativeFields(value);
                }
                else
                {
                    _hours.Maximum = 23;
                    _slider.Maximum = 143;
                    SetAbsoluteFields(value);
                }
            }
            finally { _updating = false; }
            UpdateModeVisuals();
            UpdateLayout();
            UpdatePreview();
        }

        private void UpdateModeVisuals()
        {
            StyleModeButton(_modeRelative, _relative);
            StyleModeButton(_modeAbsolute, !_relative);
            for (int i = 0; i < _chipButtons.Length; i++) _chipButtons[i].Visible = _relative;
            if (_remember != null) _remember.Visible = _relative && _showRemember;
        }

        private static void StyleModeButton(Button button, bool selected)
        {
            button.BackColor = selected ? AccentColor : InputColor;
            button.FlatAppearance.MouseOverBackColor = selected ? AccentHover : NeutralHover;
            button.FlatAppearance.MouseDownBackColor = selected ? AccentDown : NeutralDown;
        }

        private void UpdateLayout()
        {
            int dialogW = S(DialogWidth);
            int marginX = S(MarginX);
            int contentW = dialogW - marginX * 2;
            int y = S(14);
            int tabW = (contentW - S(TabGap)) / 2;
            int tabH = S(TabHeight);
            _modeRelative.Location = new Point(marginX, y);
            _modeRelative.Size = new Size(tabW, tabH);
            _modeAbsolute.Location = new Point(marginX + tabW + S(TabGap), y);
            _modeAbsolute.Size = new Size(contentW - tabW - S(TabGap), tabH);
            y += tabH + S(12);

            int fieldH = _hours.PreferredHeight;
            int startX = (dialogW - (S(FieldWidth) * 2 + S(ColonWidth))) / 2;
            _hours.Location = new Point(startX, y);
            _hours.Size = new Size(S(FieldWidth), fieldH);
            _minutes.Location = new Point(startX + S(FieldWidth) + S(ColonWidth), y);
            _minutes.Size = new Size(S(FieldWidth), fieldH);
            _colon.Location = new Point(startX + S(FieldWidth), y);
            _colon.Size = new Size(S(ColonWidth), fieldH);
            y += fieldH + S(10);

            int previewH = _previewFont.Height + S(2);
            _preview.Location = new Point(marginX, y);
            _preview.Size = new Size(contentW, previewH);
            y += previewH + S(10);

            int stepPad = S(12);
            int stepBackW = Math.Max(S(50), TextRenderer.MeasureText(_stepBack.Text, Font).Width + stepPad);
            int stepForwardW = Math.Max(S(50), TextRenderer.MeasureText(_stepForward.Text, Font).Width + stepPad);
            int sliderGap = S(6);
            int sliderW = Math.Max(S(40), contentW - stepBackW - stepForwardW - sliderGap * 2);
            int sliderH = Math.Max(S(26), Font.Height + S(10));
            _stepBack.Location = new Point(marginX, y);
            _stepBack.Size = new Size(stepBackW, sliderH);
            _slider.Location = new Point(marginX + stepBackW + sliderGap, y);
            _slider.Size = new Size(sliderW, sliderH);
            _stepForward.Location = new Point(marginX + contentW - stepForwardW, y);
            _stepForward.Size = new Size(stepForwardW, sliderH);
            y += sliderH;

            if (_relative)
            {
                y += S(8);
                int chipGap = S(6);
                int chipH = Math.Max(S(24), Font.Height + S(10));
                int totalNeed = 0;
                int[] widths = new int[_chipButtons.Length];
                for (int i = 0; i < _chipButtons.Length; i++)
                {
                    widths[i] = Math.Max(S(40), TextRenderer.MeasureText(_chipButtons[i].Text, Font).Width + S(12));
                    totalNeed += widths[i];
                }
                totalNeed += chipGap * (_chipButtons.Length - 1);
                if (totalNeed > contentW)
                {
                    int available = Math.Max(1, contentW - chipGap * (_chipButtons.Length - 1));
                    int sum = 0;
                    for (int i = 0; i < widths.Length; i++) sum += widths[i];
                    int used = 0;
                    for (int i = 0; i < widths.Length; i++)
                    {
                        int w = i == widths.Length - 1
                            ? Math.Max(1, available - used)
                            : Math.Max(1, widths[i] * available / Math.Max(1, sum));
                        widths[i] = w;
                        used += w;
                    }
                }
                int x = marginX;
                for (int i = 0; i < _chipButtons.Length; i++)
                {
                    _chipButtons[i].Location = new Point(x, y);
                    _chipButtons[i].Size = new Size(widths[i], chipH);
                    x += widths[i] + chipGap;
                }
                y += chipH;
            }

            if (_remember != null && _relative)
            {
                y += S(10);
                int rememberH = Math.Max(S(22), Font.Height + S(8));
                _remember.Location = new Point(marginX, y);
                _remember.Size = new Size(contentW, rememberH);
                y += rememberH;
            }

            y += S(12);
            int buttonH = Math.Max(S(28), Font.Height + S(12));
            int buttonPad = S(22);
            int okW = Math.Max(S(76), TextRenderer.MeasureText(_ok.Text, Font).Width + buttonPad);
            int cancelW = Math.Max(S(76), TextRenderer.MeasureText(_cancel.Text, Font).Width + buttonPad);
            int buttonGap = S(8);
            int cancelX = marginX + contentW - cancelW;
            int okX = cancelX - buttonGap - okW;
            _ok.Location = new Point(okX, y);
            _ok.Size = new Size(okW, buttonH);
            _cancel.Location = new Point(cancelX, y);
            _cancel.Size = new Size(cancelW, buttonH);
            y += buttonH + S(14);
            ClientSize = new Size(dialogW, y);
        }

        private void Commit()
        {
            _updating = true;
            try
            {
                if (_relative) SetRelativeFields(SnapToTen(RawTotal()));
                else SetAbsoluteFields(ClockMinutes());
            }
            finally { _updating = false; }
            UpdatePreview();
        }

        private void AcceptDialog()
        {
            if (_accepted) return;
            _accepted = true;
            Commit();
            DialogResult = DialogResult.OK;
            Close();
        }

        private void StepTime(int deltaMinutes)
        {
            if (_relative)
            {
                ApplyRelativeTotal(DurationMinutes + deltaMinutes);
                return;
            }
            int index = Math.Max(0, Math.Min(_slider.Maximum, _slider.Value + deltaMinutes / 10));
            _updating = true;
            try
            {
                _slider.Value = index;
                SetAbsoluteFromIndex(index);
            }
            finally { _updating = false; }
            UpdatePreview();
        }

        private void ApplyRelativeTotal(int totalMinutes)
        {
            int total = SnapToTen(totalMinutes);
            _updating = true;
            try { SetRelativeFields(total); }
            finally { _updating = false; }
            UpdatePreview();
        }

        private void OnFieldsChanged()
        {
            if (_updating) return;
            _updating = true;
            try
            {
                int value = _relative
                    ? SnapToTen(RawTotal()) / 10
                    : SliderIndexForClock(ClockMinutes());
                value = Math.Max(_slider.Minimum, Math.Min(_slider.Maximum, value));
                if (_slider.Value != value) _slider.Value = value;
            }
            finally { _updating = false; }
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            if (_relative)
            {
                int total = SnapToTen(RawTotal());
                string time = _now.AddMinutes((double)total).ToString("HH:mm", CultureInfo.InvariantCulture);
                _preview.Text = FormatDuration(total) + " · " + Loc.T("previewAt", time);
            }
            else
            {
                DateTime target = ClockTime;
                string time = target.ToString("HH:mm", CultureInfo.InvariantCulture);
                bool isToday = target.Date == _now.Date;
                string day = Loc.T(isToday ? "previewToday" : "previewTomorrow", time);
                int offset = Math.Max(0, (int)Math.Round((target - _now).TotalMinutes / 10.0) * 10);
                _preview.Text = day + " · " + Loc.T("previewIn", FormatDuration(offset));
            }
            UpdateChipSelection();
        }

        private static string FormatDuration(int totalMinutes)
        {
            int hours = totalMinutes / 60;
            int minutes = totalMinutes % 60;
            if (hours == 0) return Loc.T("durMin", minutes);
            if (minutes == 0) return Loc.T("durHour", hours);
            return Loc.T("durHM", hours, minutes);
        }

        private void UpdateChipSelection()
        {
            int current = _relative ? SnapToTen(RawTotal()) : -1;
            for (int i = 0; i < _chipButtons.Length; i++)
            {
                bool selected = current == _chipMinutes[i];
                _chipButtons[i].BackColor = selected ? AccentColor : InputColor;
                _chipButtons[i].FlatAppearance.MouseOverBackColor = selected ? AccentHover : NeutralHover;
                _chipButtons[i].FlatAppearance.MouseDownBackColor = selected ? AccentDown : NeutralDown;
            }
        }

        private NumericUpDown MakeSpin(int min, int max, int value)
        {
            NumericUpDown spin = new NumericUpDown();
            spin.Minimum = min;
            spin.Maximum = max;
            spin.Value = Math.Max(min, Math.Min(max, value));
            spin.Font = _fieldFont;
            spin.BackColor = InputColor;
            spin.ForeColor = Color.White;
            spin.BorderStyle = BorderStyle.FixedSingle;
            spin.TextAlign = HorizontalAlignment.Center;
            spin.Width = S(FieldWidth);
            return spin;
        }

        private static Button MakeFlatButton(string text, Color back, Color hover, Color down)
        {
            Button button = new Button();
            button.Text = text;
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.BackColor = back;
            button.ForeColor = Color.White;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = down;
            button.Cursor = Cursors.Hand;
            button.UseMnemonic = false;
            return button;
        }

        private static bool IsDigitKey(Keys key)
        {
            return (key >= Keys.D0 && key <= Keys.D9) ||
                   (key >= Keys.NumPad0 && key <= Keys.NumPad9);
        }

        private void WireSpin(NumericUpDown spin)
        {
            spin.ValueChanged += delegate { if (!_updating) OnFieldsChanged(); };
            spin.TextChanged += delegate { if (!_updating) OnFieldsChanged(); };
            spin.Enter += delegate { spin.Select(0, spin.Text.Length); };
            spin.KeyPress += delegate(object sender, KeyPressEventArgs e)
            {
                if (e.KeyChar == '\r')
                {
                    e.Handled = true;
                    AcceptDialog();
                    return;
                }
                if (spin == _hours && char.IsDigit(e.KeyChar))
                    _hourDigits++;
            };
            spin.KeyUp += delegate(object sender, KeyEventArgs e)
            {
                if (spin != _hours) return;
                if (e.KeyCode == Keys.Back || e.KeyCode == Keys.Delete)
                {
                    _hourDigits = 0;
                    return;
                }
                if (!IsDigitKey(e.KeyCode)) return;
                if (_hourDigits >= 2 || _hours.Text.Length >= 2)
                {
                    _hourDigits = 0;
                    _minutes.Focus();
                    _minutes.Select(0, _minutes.Text.Length);
                }
            };
            spin.Leave += delegate
            {
                if (spin == _hours) _hourDigits = 0;
            };
        }

        private int S(int value)
        {
            return (int)Math.Round(value * _scale);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                if (_fieldFont != null)
                {
                    _fieldFont.Dispose();
                    _fieldFont = null;
                }
                if (_previewFont != null)
                {
                    _previewFont.Dispose();
                    _previewFont = null;
                }
            }
        }
    }
}
