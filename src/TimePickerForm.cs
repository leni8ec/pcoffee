using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace Pcoffee
{
    // Compact time picker: concrete clock time, relative duration controls, and a short hint.
    internal sealed class TimePickerForm : Form
    {
        private static readonly Color BgColor = Color.FromArgb(32, 32, 32);
        private static readonly Color TextColor = Color.FromArgb(240, 240, 240);
        private static readonly Color MutedColor = Color.FromArgb(184, 184, 184);
        private static readonly Color ErrorColor = Color.FromArgb(230, 160, 120);
        private static readonly Color InputColor = Color.FromArgb(48, 48, 48);
        private static readonly Color CardColor = Color.FromArgb(42, 42, 42);
        private static readonly Color CardBorderColor = Color.FromArgb(62, 62, 62);
        private static readonly Color AccentColor = Color.FromArgb(169, 113, 69);
        private static readonly Color AccentHover = Color.FromArgb(184, 125, 80);
        private static readonly Color AccentDown = Color.FromArgb(142, 93, 58);
        private static readonly Color CancelColor = Color.FromArgb(55, 55, 55);
        private static readonly Color NeutralHover = Color.FromArgb(66, 66, 66);
        private static readonly Color NeutralDown = Color.FromArgb(38, 38, 38);

        private const int DialogWidth = 320;
        private const int MarginX = 18;
        private const int MaxMinutes = 1440;
        internal const double InputIdleResetSeconds = 2.0;

        private readonly Label _fieldAt;
        private readonly RoundedPanel _targetBox;
        private readonly TextBox _target;
        private readonly Label _day;
        private readonly Label _caption;
        private readonly TrackBar _slider;
        private readonly Button _stepBack;
        private readonly Button _stepForward;
        private readonly Button _ok;
        private readonly Button _cancel;
        private readonly Button[] _chipButtons;
        private readonly int[] _chipMinutes;
        private readonly RoundedPanel _hintPanel;
        private readonly Label _hintIcon;
        private readonly Label _hintText;
        private readonly CountdownBar _countdown;
        private readonly System.Windows.Forms.Timer _countdownTimer;
        private readonly Stopwatch _countdownWatch = new Stopwatch();
        private readonly DateTime _now;
        private readonly float _scale;
        private Font _targetFont;
        private Font _hintFont;
        private Font _captionFont;
        private Bitmap _hintIconImage;
        private bool _updating;
        private bool _accepted;
        private bool _relative;
        private int _durationMinutes;
        private DateTime _targetTime;
        private string _error;
        private string _quickBuffer = "";
        private int _quickBackupDuration;
        private DateTime _quickBackupTarget;
        private bool _quickBackupRelative;
        private DateTime _lastInputUtc = DateTime.MinValue;

        public bool IsValid { get { return _error == null; } }
        public bool IsRelative { get { return _error == null && _relative; } }
        public int DurationMinutes { get { return _error == null ? _durationMinutes : 0; } }
        public DateTime ClockTime { get { return _targetTime; } }
        internal double CountdownFraction { get { return _countdown.Fraction; } }

        public TimePickerForm(string title, DateTime now, int initialMinutes)
        {
            _now = now;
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

            _targetFont = new Font(Font.FontFamily, 18f, FontStyle.Bold);
            _hintFont = new Font(Font.FontFamily, 8.5f, FontStyle.Regular);
            _captionFont = new Font(Font.FontFamily, 9.5f, FontStyle.Regular);

            _fieldAt = new Label();
            _fieldAt.Text = Loc.T("fieldAt");
            _fieldAt.AutoSize = false;
            _fieldAt.BackColor = BgColor;
            _fieldAt.ForeColor = MutedColor;
            _fieldAt.Font = _captionFont;
            _fieldAt.TextAlign = ContentAlignment.MiddleLeft;
            _fieldAt.UseMnemonic = false;

            _targetBox = new RoundedPanel(InputColor, CardBorderColor, S(6));
            _target = new TextBox();
            _target.Font = _targetFont;
            _target.BackColor = InputColor;
            _target.ForeColor = Color.White;
            _target.BorderStyle = BorderStyle.None;
            _target.TextAlign = HorizontalAlignment.Center;
            _target.MaxLength = 5;
            _target.AccessibleName = Loc.T("timeInput");
            _targetBox.Controls.Add(_target);
            _target.TextChanged += delegate { if (!_updating) ParseTargetText(); };
            _target.Enter += delegate
            {
                _targetBox.BorderColor = AccentColor;
                _targetBox.Invalidate();
                _target.SelectAll();
                _quickBuffer = "";
                StopCountdown();
            };
            _target.Leave += delegate
            {
                _targetBox.BorderColor = CardBorderColor;
                _targetBox.Invalidate();
                _quickBuffer = "";
                StopCountdown();
                if (_error == null) SetTargetText(_targetTime.ToString("HH:mm", CultureInfo.InvariantCulture));
            };
            _target.KeyPress += delegate(object sender, KeyPressEventArgs e)
            {
                if (char.IsControl(e.KeyChar)) return;
                if (e.KeyChar == '.' || e.KeyChar == ',' || e.KeyChar == '-' || e.KeyChar == ':')
                {
                    e.Handled = true;
                    InsertClockSeparator();
                    return;
                }
                if (!char.IsDigit(e.KeyChar)) e.Handled = true;
            };

            _day = new Label();
            _day.AutoSize = false;
            _day.BackColor = BgColor;
            _day.ForeColor = MutedColor;
            _day.Font = _captionFont;
            _day.TextAlign = ContentAlignment.MiddleLeft;
            _day.UseMnemonic = false;

            _caption = new Label();
            _caption.AutoSize = false;
            _caption.BackColor = BgColor;
            _caption.ForeColor = MutedColor;
            _caption.Font = _captionFont;
            _caption.TextAlign = ContentAlignment.MiddleCenter;
            _caption.AutoEllipsis = true;
            _caption.UseMnemonic = false;

            _slider = new TrackBar();
            _slider.AutoSize = false;
            _slider.Minimum = 1;
            _slider.Maximum = MaxMinutes;
            _slider.TickStyle = TickStyle.None;
            _slider.SmallChange = 10;
            _slider.LargeChange = 10;
            _slider.BackColor = BgColor;
            _slider.ForeColor = TextColor;
            _slider.AccessibleName = Loc.T("slider");
            _slider.Enter += delegate { ResetQuickEntry(); };
            _slider.MouseDown += delegate { ResetQuickEntry(); };
            _slider.ValueChanged += delegate
            {
                if (_updating) return;
                ResetQuickEntry();
                ApplyRelativeMinutes(_slider.Value);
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

            string[] chipKeys = { "m30", "h1", "h2", "h3", "h5" };
            int[] chipValues = { 30, 60, 120, 180, 300 };
            _chipButtons = new Button[chipValues.Length];
            _chipMinutes = new int[chipValues.Length];
            for (int i = 0; i < chipValues.Length; i++)
            {
                int preset = chipValues[i];
                Button chip = MakeFlatButton(Loc.T(chipKeys[i]), InputColor, NeutralHover, NeutralDown);
                chip.Click += delegate
                {
                    ResetQuickEntry();
                    ApplyRelativeMinutes(preset);
                };
                _chipButtons[i] = chip;
                _chipMinutes[i] = preset;
            }

            _hintPanel = new RoundedPanel(CardColor, CardBorderColor, S(8));

            _hintIconImage = MakeInfoIcon(S(18));
            _hintIcon = new Label();
            _hintIcon.AutoSize = false;
            _hintIcon.BackColor = CardColor;
            _hintIcon.Image = _hintIconImage;
            _hintIcon.ImageAlign = ContentAlignment.MiddleCenter;
            _hintIcon.UseMnemonic = false;

            _hintText = new Label();
            _hintText.Text = Loc.T("inputHint");
            _hintText.AutoSize = false;
            _hintText.BackColor = CardColor;
            _hintText.ForeColor = MutedColor;
            _hintText.Font = _hintFont;
            _hintText.TextAlign = ContentAlignment.MiddleLeft;
            _hintText.UseMnemonic = false;

            _hintPanel.Controls.Add(_hintIcon);
            _hintPanel.Controls.Add(_hintText);

            _countdown = new CountdownBar();
            _countdown.Name = "inputCountdown";
            _countdown.Size = new Size(S(72), S(8));

            _countdownTimer = new System.Windows.Forms.Timer();
            _countdownTimer.Interval = 20;
            _countdownTimer.Tick += delegate { UpdateCountdown(); };

            Control[] controls = new Control[]
            {
                _fieldAt, _targetBox, _day, _caption, _stepBack, _slider, _stepForward,
                _hintPanel, _countdown, _ok, _cancel
            };
            Controls.AddRange(controls);
            for (int i = 0; i < _chipButtons.Length; i++) Controls.Add(_chipButtons[i]);
            MouseDown += delegate { ReleaseFieldFocus(); };
            foreach (Control c in new Control[] { _fieldAt, _day, _caption, _hintPanel, _hintIcon, _hintText, _countdown })
                c.MouseDown += delegate { ReleaseFieldFocus(); };

            _target.TabIndex = 0;
            _slider.TabIndex = 1;
            _stepBack.TabIndex = 2;
            _stepForward.TabIndex = 3;
            for (int i = 0; i < _chipButtons.Length; i++) _chipButtons[i].TabIndex = 4 + i;
            _ok.TabIndex = 9;
            _cancel.TabIndex = 10;

            AcceptButton = _ok;
            CancelButton = _cancel;

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    AcceptDialog();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
            KeyPress += OnGlobalKeyPress;
            Deactivate += delegate
            {
                ReleaseFieldFocus();
                _quickBuffer = "";
                StopCountdown();
            };
            Shown += delegate { ActiveControl = null; };

            UpdateLayout();
            _updating = false;
            ApplyRelativeMinutes(initialMinutes);
        }

        internal static bool ShouldRestartEntry(DateTime lastInputUtc, DateTime nowUtc)
        {
            if (lastInputUtc == DateTime.MinValue) return true;
            return (nowUtc - lastInputUtc).TotalSeconds >= InputIdleResetSeconds;
        }

        private void InsertClockSeparator()
        {
            int start = _target.SelectionStart;
            int len = _target.SelectionLength;
            string text = _target.Text ?? "";
            if (start > text.Length) start = text.Length;
            if (start + len > text.Length) len = text.Length - start;
            string before = text.Substring(0, start);
            string after = text.Substring(start + len);
            string remaining = before + after;
            if (len == 0 && remaining.IndexOf(':') >= 0) return;
            if (before.EndsWith(":")) return;
            if (before.Length == 0 || !char.IsDigit(before[before.Length - 1]))
                before = before + "0";
            string candidate = before + ":" + after;
            if (candidate.Length > _target.MaxLength)
                candidate = candidate.Substring(0, _target.MaxLength);
            _updating = true;
            try
            {
                _target.Text = candidate;
                _target.SelectionStart = Math.Min(candidate.Length, before.Length + 1);
                _target.SelectionLength = 0;
            }
            finally { _updating = false; }
            ParseTargetText();
        }

        private Bitmap MakeInfoIcon(int size)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(CardColor);
                using (SolidBrush accent = new SolidBrush(AccentColor))
                    g.FillEllipse(accent, 0, 0, size - 1, size - 1);
                using (Font font = new Font(Font.FontFamily, size * 0.58f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush white = new SolidBrush(Color.White))
                using (StringFormat format = new StringFormat())
                {
                    format.Alignment = StringAlignment.Center;
                    format.LineAlignment = StringAlignment.Center;
                    g.DrawString("i", font, white, new RectangleF(0, 0, size, size - 1), format);
                }
            }
            return bmp;
        }

        private void MarkTyped()
        {
            _lastInputUtc = DateTime.UtcNow;
            _countdownWatch.Restart();
            _countdown.Fraction = 1.0;
            if (!_countdownTimer.Enabled) _countdownTimer.Start();
        }

        private void StopCountdown()
        {
            _countdownTimer.Stop();
            _countdownWatch.Reset();
            _lastInputUtc = DateTime.MinValue;
            _countdown.Fraction = 0;
        }

        private void UpdateCountdown()
        {
            if (!_countdownWatch.IsRunning)
            {
                StopCountdown();
                return;
            }
            double elapsed = _countdownWatch.Elapsed.TotalSeconds;
            double remaining = 1.0 - elapsed / InputIdleResetSeconds;
            if (remaining <= 0)
            {
                _countdownTimer.Stop();
                _countdownWatch.Reset();
                _countdown.Fraction = 0;
                _lastInputUtc = DateTime.MinValue;
                if (_quickBuffer.Length > 0)
                {
                    bool hadError = _error != null;
                    _quickBuffer = "";
                    if (hadError)
                    {
                        RestoreQuickBackup();
                    }
                    else
                    {
                        SetTargetText(_targetTime.ToString("HH:mm", CultureInfo.InvariantCulture));
                        UpdateState();
                    }
                }
                return;
            }
            _countdown.Fraction = remaining;
        }

        private void ReleaseFieldFocus()
        {
            if (_target.Focused || ActiveControl == _target)
            {
                ActiveControl = null;
                _quickBuffer = "";
                StopCountdown();
                return;
            }
            if (_quickBuffer.Length > 0)
            {
                bool hadError = _error != null;
                _quickBuffer = "";
                StopCountdown();
                if (hadError)
                {
                    RestoreQuickBackup();
                }
                else
                {
                    SetTargetText(_targetTime.ToString("HH:mm", CultureInfo.InvariantCulture));
                    UpdateState();
                }
            }
        }

        private void ResetQuickEntry()
        {
            bool hadError = _error != null && _quickBuffer.Length > 0;
            _quickBuffer = "";
            StopCountdown();
            if (hadError) RestoreQuickBackup();
            if (_target.Focused) _target.SelectAll();
        }

        private void SnapshotQuickEntry()
        {
            _quickBackupDuration = _durationMinutes;
            _quickBackupTarget = _targetTime;
            _quickBackupRelative = _relative;
        }

        private void RestoreQuickBackup()
        {
            _durationMinutes = _quickBackupDuration;
            _targetTime = _quickBackupTarget;
            _relative = _quickBackupRelative;
            _error = null;
            _updating = true;
            try
            {
                if (_slider.Value != _durationMinutes) _slider.Value = _durationMinutes;
                _target.Text = _targetTime.ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            finally { _updating = false; }
            UpdateState();
        }

        private void SetTargetText(string text)
        {
            _updating = true;
            try { _target.Text = text; }
            finally { _updating = false; }
        }

        private void ApplyRelativeMinutes(int minutes)
        {
            if (minutes < 1)
            {
                _error = Loc.T("inputInvalid");
                UpdateState();
                return;
            }
            if (minutes > MaxMinutes)
            {
                _error = Loc.T("inputTooLong");
                UpdateState();
                return;
            }
            _relative = true;
            _durationMinutes = minutes;
            _targetTime = _now.AddMinutes(minutes);
            _error = null;
            _updating = true;
            try
            {
                if (_slider.Value != minutes) _slider.Value = minutes;
                _target.Text = _targetTime.ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            finally { _updating = false; }
            UpdateState();
        }

        private void ParseTargetText()
        {
            string raw = (_target.Text ?? "").Trim();
            bool absolute;
            int minutes;
            DateTime clock;
            if (raw.Length == 0)
            {
                _error = Loc.T("timeInvalid");
                UpdateState();
                return;
            }
            if (!TimeSpec.TryParse(raw, _now, out absolute, out minutes, out clock))
            {
                bool hasSeparator = raw.IndexOfAny(new[] { '.', ',', '-', ':' }) >= 0;
                bool allDigits = true;
                foreach (char c in raw) if (!char.IsDigit(c)) allDigits = false;
                _error = Loc.T(hasSeparator || !allDigits ? "timeInvalid" : "inputInvalid");
                UpdateState();
                return;
            }
            if (absolute)
            {
                _relative = false;
                _targetTime = clock;
                int duration = (int)Math.Round((_targetTime - _now).TotalMinutes);
                _durationMinutes = Math.Max(1, Math.Min(MaxMinutes, duration));
            }
            else
            {
                if (minutes > MaxMinutes)
                {
                    _error = Loc.T("inputTooLong");
                    UpdateState();
                    return;
                }
                _relative = true;
                _durationMinutes = minutes;
                _targetTime = _now.AddMinutes(minutes);
            }
            _error = null;
            _updating = true;
            try
            {
                if (_slider.Value != _durationMinutes) _slider.Value = _durationMinutes;
            }
            finally { _updating = false; }
            UpdateState();
        }

        private void UpdateState()
        {
            if (_error != null)
            {
                _day.Text = "";
                _caption.ForeColor = ErrorColor;
                _caption.Text = _error;
            }
            else
            {
                _day.Text = _targetTime.Date == _now.Date ? Loc.T("today") : Loc.T("tomorrow");
                _caption.ForeColor = MutedColor;
                _caption.Text = Loc.T("previewIn", FormatDuration(_durationMinutes));
            }
            _ok.Enabled = _error == null;
            SetButtonPalette(_ok,
                _error == null ? AccentColor : CancelColor,
                _error == null ? AccentHover : NeutralHover,
                _error == null ? AccentDown : NeutralDown);
            int current = _error == null && _relative ? _durationMinutes : -1;
            for (int i = 0; i < _chipButtons.Length; i++)
            {
                bool selected = current == _chipMinutes[i];
                SetButtonPalette(_chipButtons[i],
                    selected ? AccentColor : InputColor,
                    selected ? AccentHover : NeutralHover,
                    selected ? AccentDown : NeutralDown);
            }
        }

        private static void SetButtonPalette(Button button, Color normal, Color hover, Color down)
        {
            RoundedButton rounded = button as RoundedButton;
            if (rounded != null)
            {
                rounded.SetPalette(normal, hover, down);
                return;
            }
            button.BackColor = normal;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = down;
        }

        private static string FormatDuration(int totalMinutes)
        {
            int hours = totalMinutes / 60;
            int minutes = totalMinutes % 60;
            if (hours == 0) return Loc.T("durMin", minutes);
            if (minutes == 0) return Loc.T("durHour", hours);
            return Loc.T("durHM", hours, minutes);
        }

        private void StepTime(int deltaMinutes)
        {
            ResetQuickEntry();
            int next = Math.Max(1, Math.Min(MaxMinutes, _durationMinutes + deltaMinutes));
            ApplyRelativeMinutes(next);
        }

        private void OnGlobalKeyPress(object sender, KeyPressEventArgs e)
        {
            if (_target.Focused) return;
            if (e.KeyChar == '\b')
            {
                e.Handled = true;
                QuickBackspace();
                return;
            }
            if (char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
                QuickDigit(e.KeyChar);
                return;
            }
            if (e.KeyChar == '.' || e.KeyChar == ':' || e.KeyChar == '-' || e.KeyChar == ',')
            {
                e.Handled = true;
                QuickSeparator();
            }
        }

        private void QuickDigit(char digit)
        {
            DateTime nowUtc = DateTime.UtcNow;
            if (ShouldRestartEntry(_lastInputUtc, nowUtc)) _quickBuffer = "";
            if (_quickBuffer.Length == 0) SnapshotQuickEntry();
            if (_quickBuffer.IndexOf(':') >= 0)
            {
                if (_quickBuffer.Length >= 5) return;
                _quickBuffer += digit;
                MarkTyped();
                ShowQuickClockBuffer();
                return;
            }
            if (_quickBuffer.Length >= 4) return;
            _quickBuffer += digit;
            MarkTyped();
            int minutes;
            if (!int.TryParse(_quickBuffer, NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes)) return;
            if (minutes < 1)
            {
                _error = Loc.T("inputInvalid");
                UpdateState();
                return;
            }
            if (minutes > MaxMinutes)
            {
                _error = Loc.T("inputTooLong");
                UpdateState();
                return;
            }
            ApplyRelativeMinutes(minutes);
        }

        private void QuickSeparator()
        {
            DateTime nowUtc = DateTime.UtcNow;
            if (ShouldRestartEntry(_lastInputUtc, nowUtc)) _quickBuffer = "";
            if (_quickBuffer.IndexOf(':') >= 0) return;
            if (_quickBuffer.Length == 0)
            {
                SnapshotQuickEntry();
                _quickBuffer = "0";
            }
            _quickBuffer += ":";
            MarkTyped();
            ShowQuickClockBuffer();
        }

        private void ShowQuickClockBuffer()
        {
            _updating = true;
            try { _target.Text = _quickBuffer; }
            finally { _updating = false; }
            ParseTargetText();
        }

        private void QuickBackspace()
        {
            DateTime nowUtc = DateTime.UtcNow;
            if (ShouldRestartEntry(_lastInputUtc, nowUtc)) _quickBuffer = "";
            if (_quickBuffer.Length == 0) return;
            _quickBuffer = _quickBuffer.Substring(0, _quickBuffer.Length - 1);
            if (_quickBuffer.Length == 0)
            {
                RestoreQuickBackup();
                StopCountdown();
                return;
            }
            MarkTyped();
            if (_quickBuffer.IndexOf(':') >= 0)
            {
                ShowQuickClockBuffer();
                return;
            }
            int minutes;
            if (!int.TryParse(_quickBuffer, NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes)) return;
            if (minutes < 1) _error = Loc.T("inputInvalid");
            else if (minutes > MaxMinutes) _error = Loc.T("inputTooLong");
            else { ApplyRelativeMinutes(minutes); return; }
            UpdateState();
        }

        private void AcceptDialog()
        {
            if (_accepted || _error != null) return;
            _accepted = true;
            _quickBuffer = "";
            StopCountdown();
            SetTargetText(_targetTime.ToString("HH:mm", CultureInfo.InvariantCulture));
            UpdateState();
            DialogResult = DialogResult.OK;
            if (Visible) Close();
        }

        private void UpdateLayout()
        {
            int dialogW = S(DialogWidth);
            int marginX = S(MarginX);
            int contentW = dialogW - marginX * 2;
            int y = S(12);

            int textH = _target.PreferredHeight;
            int targetH = textH + S(8);
            int fieldW = S(104);
            int labelW = Math.Max(S(16), TextRenderer.MeasureText(_fieldAt.Text, _captionFont).Width + S(2));
            int dayW = Math.Max(
                TextRenderer.MeasureText(Loc.T("today"), _captionFont).Width,
                TextRenderer.MeasureText(Loc.T("tomorrow"), _captionFont).Width) + S(2);
            int gap = S(8);
            int rowW = labelW + gap + fieldW + gap + dayW;
            int startX = Math.Max(marginX, (dialogW - rowW) / 2);
            _fieldAt.Location = new Point(startX, y);
            _fieldAt.Size = new Size(labelW, targetH);
            _targetBox.Location = new Point(startX + labelW + gap, y);
            _targetBox.Size = new Size(fieldW, targetH);
            _target.Location = new Point(S(3), (targetH - textH) / 2);
            _target.Size = new Size(fieldW - S(6), textH);
            _day.Location = new Point(startX + labelW + gap + fieldW + gap, y);
            _day.Size = new Size(dayW, targetH);
            y += targetH + S(4);

            int captionH = _captionFont.Height + S(2);
            _caption.Location = new Point(marginX, y);
            _caption.Size = new Size(contentW, captionH);
            y += captionH + S(8);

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
            y += sliderH + S(8);

            int chipGap = S(5);
            int chipH = Math.Max(S(24), Font.Height + S(10));
            int totalNeed = 0;
            int[] widths = new int[_chipButtons.Length];
            for (int i = 0; i < _chipButtons.Length; i++)
            {
                widths[i] = Math.Max(S(38), TextRenderer.MeasureText(_chipButtons[i].Text, Font).Width + S(10));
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
            y += chipH + S(10);

            int hintPad = S(9);
            int iconW = S(20);
            int hintGap = S(6);
            int hintTextW = contentW - hintPad * 2 - iconW - hintGap;
            Size hintSize = TextRenderer.MeasureText(_hintText.Text, _hintFont, new Size(hintTextW, 1000),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            int hintTextH = Math.Max(_hintFont.Height, hintSize.Height);
            int hintH = hintTextH + hintPad * 2;
            _hintPanel.Location = new Point(marginX, y);
            _hintPanel.Size = new Size(contentW, hintH);
            _hintIcon.Location = new Point(hintPad, hintPad);
            _hintIcon.Size = new Size(iconW, hintTextH);
            _hintText.Location = new Point(hintPad + iconW + hintGap, hintPad);
            _hintText.Size = new Size(hintTextW, hintTextH);
            y += hintH + S(10);

            int buttonH = Math.Max(S(28), Font.Height + S(12));
            int pillH = S(8);
            _countdown.Location = new Point(marginX, y + (buttonH - pillH) / 2);
            _countdown.Size = new Size(S(72), pillH);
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
            y += buttonH + S(12);
            ClientSize = new Size(dialogW, y);
        }

        private Button MakeFlatButton(string text, Color back, Color hover, Color down)
        {
            return new RoundedButton(text, back, hover, down, S(6));
        }

        private static GraphicsPath RoundedRect(Rectangle rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Max(1f, radius * 2f);
            if (rect.Width <= 0 || rect.Height <= 0) return path;
            float maxD = Math.Min(rect.Width, rect.Height);
            if (d > maxD) d = maxD;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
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
                if (_targetFont != null) { _targetFont.Dispose(); _targetFont = null; }
                if (_hintFont != null) { _hintFont.Dispose(); _hintFont = null; }
                if (_captionFont != null) { _captionFont.Dispose(); _captionFont = null; }
                if (_hintIconImage != null) { _hintIconImage.Dispose(); _hintIconImage = null; }
                if (_countdownTimer != null) _countdownTimer.Dispose();
            }
        }

        private sealed class CountdownBar : Panel
        {
            private double _fraction;

            public double Fraction
            {
                get { return _fraction; }
                set
                {
                    if (_fraction == value) return;
                    _fraction = value;
                    Invalidate();
                }
            }

            public CountdownBar()
            {
                DoubleBuffered = true;
                TabStop = false;
                BackColor = BgColor;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle track = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath path = RoundedRect(track, Height / 2f))
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(58, 58, 58)))
                    e.Graphics.FillPath(brush, path);
                if (_fraction <= 0) return;
                int fillW = Math.Max(1, (int)Math.Round((Width - 2) * _fraction));
                Rectangle fill = new Rectangle(0, 0, fillW, Height - 1);
                using (GraphicsPath path = RoundedRect(fill, Math.Min(Height / 2f, fillW / 2f)))
                using (SolidBrush brush = new SolidBrush(AccentColor))
                    e.Graphics.FillPath(brush, path);
            }
        }

        private sealed class RoundedPanel : Panel
        {
            public Color FillColor;
            public Color BorderColor;
            private readonly int _radius;

            public RoundedPanel(Color fill, Color border, int radius)
            {
                FillColor = fill;
                BorderColor = border;
                _radius = radius;
                DoubleBuffered = true;
                BackColor = BgColor;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(BgColor);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath path = RoundedRect(rect, _radius))
                {
                    using (SolidBrush brush = new SolidBrush(FillColor))
                        e.Graphics.FillPath(brush, path);
                    using (Pen pen = new Pen(BorderColor))
                        e.Graphics.DrawPath(pen, path);
                }
            }
        }

        private sealed class RoundedButton : Button
        {
            private Color _normal;
            private Color _hover;
            private Color _down;
            private readonly int _radius;
            private bool _isHover;
            private bool _isDown;

            public RoundedButton(string text, Color normal, Color hover, Color down, int radius)
            {
                Text = text;
                _normal = normal;
                _hover = hover;
                _down = down;
                _radius = radius;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                UseVisualStyleBackColor = false;
                BackColor = BgColor;
                ForeColor = Color.White;
                UseMnemonic = false;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public void SetPalette(Color normal, Color hover, Color down)
            {
                _normal = normal;
                _hover = hover;
                _down = down;
                Invalidate();
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                _isHover = true;
                Invalidate();
                base.OnMouseEnter(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                _isHover = false;
                _isDown = false;
                Invalidate();
                base.OnMouseLeave(e);
            }

            protected override void OnMouseDown(MouseEventArgs mevent)
            {
                _isDown = true;
                Invalidate();
                base.OnMouseDown(mevent);
            }

            protected override void OnMouseUp(MouseEventArgs mevent)
            {
                _isDown = false;
                Invalidate();
                base.OnMouseUp(mevent);
            }

            protected override void OnEnabledChanged(EventArgs e)
            {
                Invalidate();
                base.OnEnabledChanged(e);
            }

            protected override void OnGotFocus(EventArgs e)
            {
                Invalidate();
                base.OnGotFocus(e);
            }

            protected override void OnLostFocus(EventArgs e)
            {
                Invalidate();
                base.OnLostFocus(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent != null ? Parent.BackColor : BgColor);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color back = !Enabled ? Color.FromArgb(55, 55, 55) : (_isDown ? _down : (_isHover ? _hover : _normal));
                Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath path = RoundedRect(rect, _radius))
                using (SolidBrush brush = new SolidBrush(back))
                    e.Graphics.FillPath(brush, path);
                if (Focused && ShowFocusCues)
                {
                    using (GraphicsPath path = RoundedRect(new Rectangle(1, 1, Width - 3, Height - 3), _radius))
                    using (Pen pen = new Pen(Color.FromArgb(140, 255, 255, 255)))
                        e.Graphics.DrawPath(pen, path);
                }
                Color fore = Enabled ? ForeColor : Color.FromArgb(145, 145, 145);
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, Height), fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
