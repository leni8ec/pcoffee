using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Pcoffee
{
    // Compact dark time picker: direct-entry fields, slider, 10-minute steps and presets.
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
        private static readonly Color CardColor = Color.FromArgb(42, 42, 42);
        private static readonly Color CardBorderColor = Color.FromArgb(62, 62, 62);

        private readonly NumericUpDown _hours;
        private readonly NumericUpDown _minutes;
        private readonly TrackBar _slider;
        private readonly CheckBox _remember;
        private readonly Label _previewMain;
        private readonly Label _previewSub;
        private readonly Button _stepBack;
        private readonly Button _stepForward;
        private readonly Button _ok;
        private readonly Button _cancel;
        private Button[] _chipButtons = new Button[0];
        private int[] _chipMinutes = new int[0];
        private Font _fieldFont;
        private Font _previewMainFont;
        private Font _previewSubFont;
        private readonly bool _absolute;
        private readonly DateTime _now;
        private readonly float _scale;
        private bool _updating;
        private bool _accepted;
        private int _hourDigits;

        public bool RememberChecked { get { return _remember != null && _remember.Checked; } }

        public int DurationMinutes
        {
            get { return SnapToTen(RawTotal()); }
        }

        public DateTime ClockTime
        {
            get
            {
                int clock = ClockMinutes();
                DateTime t = _now.Date.AddMinutes((double)clock);
                if (t <= _now) t = t.AddDays(1);
                return t;
            }
        }

        public TimePickerForm(string title, string hourLabel, string minuteLabel,
                              bool absolute, DateTime now, int initialMinutes,
                              bool showRemember, string rememberLabel, bool rememberChecked,
                              Action<bool> onRememberChanged = null)
        {
            _absolute = absolute;
            _now = now;
            _remember = null;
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

            _fieldFont = new Font(Font.FontFamily, 18f, FontStyle.Bold);
            _previewMainFont = new Font(Font.FontFamily, 14f, FontStyle.Bold);
            _previewSubFont = new Font(Font.FontFamily, 9.5f, FontStyle.Regular);

            List<Control> controls = new List<Control>();

            int dialogW = S(360);
            int marginX = S(24);
            int contentW = dialogW - marginX * 2;

            Label hourCaption = new Label();
            hourCaption.Text = hourLabel ?? "";
            hourCaption.AutoSize = false;
            hourCaption.BackColor = BgColor;
            hourCaption.ForeColor = MutedColor;
            hourCaption.TextAlign = ContentAlignment.MiddleCenter;
            hourCaption.UseMnemonic = false;

            Label minuteCaption = new Label();
            minuteCaption.Text = minuteLabel ?? "";
            minuteCaption.AutoSize = false;
            minuteCaption.BackColor = BgColor;
            minuteCaption.ForeColor = MutedColor;
            minuteCaption.TextAlign = ContentAlignment.MiddleCenter;
            minuteCaption.UseMnemonic = false;

            _hours = MakeSpin(0, _absolute ? 23 : 24, 0);
            _minutes = MakeSpin(0, 59, 0);
            _hours.AccessibleName = hourLabel;
            _minutes.AccessibleName = minuteLabel;

            Label colon = new Label();
            colon.Text = ":";
            colon.AutoSize = false;
            colon.BackColor = BgColor;
            colon.ForeColor = MutedColor;
            colon.Font = _fieldFont;
            colon.TextAlign = ContentAlignment.MiddleCenter;
            colon.UseMnemonic = false;

            Panel previewPanel = new Panel();
            previewPanel.BackColor = CardColor;
            previewPanel.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(CardBorderColor))
                    e.Graphics.DrawRectangle(pen, 0, 0, previewPanel.Width - 1, previewPanel.Height - 1);
            };

            _previewMain = new Label();
            _previewMain.AutoSize = false;
            _previewMain.BackColor = CardColor;
            _previewMain.ForeColor = TextColor;
            _previewMain.Font = _previewMainFont;
            _previewMain.TextAlign = ContentAlignment.MiddleLeft;
            _previewMain.AutoEllipsis = true;
            _previewMain.UseMnemonic = false;

            _previewSub = new Label();
            _previewSub.AutoSize = false;
            _previewSub.BackColor = CardColor;
            _previewSub.ForeColor = MutedColor;
            _previewSub.Font = _previewSubFont;
            _previewSub.TextAlign = ContentAlignment.MiddleLeft;
            _previewSub.AutoEllipsis = true;
            _previewSub.UseMnemonic = false;

            previewPanel.Controls.Add(_previewMain);
            previewPanel.Controls.Add(_previewSub);

            _slider = new TrackBar();
            _slider.AutoSize = false;
            _slider.Minimum = 0;
            _slider.Maximum = _absolute ? 143 : 144;
            _slider.TickStyle = TickStyle.None;
            _slider.SmallChange = 1;
            _slider.LargeChange = 1;
            _slider.BackColor = BgColor;
            _slider.ForeColor = TextColor;
            _slider.AccessibleName = Loc.T("slider");

            string stepBackText = Loc.T("stepMinus");
            string stepForwardText = Loc.T("stepPlus");
            _stepBack = MakeFlatButton(stepBackText, InputColor, NeutralHover, NeutralDown);
            _stepForward = MakeFlatButton(stepForwardText, InputColor, NeutralHover, NeutralDown);
            _stepBack.Click += delegate { StepTime(-10); };
            _stepForward.Click += delegate { StepTime(10); };

            string okText = Loc.T("ok");
            string cancelText = Loc.T("cancel");
            _ok = MakeFlatButton(okText, AccentColor, AccentHover, AccentDown);
            _cancel = MakeFlatButton(cancelText, CancelColor, NeutralHover, NeutralDown);
            _ok.Click += delegate { AcceptDialog(); };
            _cancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            // Vertical layout.
            int y = S(14);
            int captionH = Font.Height;
            int fieldW = S(132);
            int fieldGap = contentW - fieldW * 2;
            int fieldH = _hours.PreferredHeight;
            int fieldTop = y + captionH + S(4);

            hourCaption.Location = new Point(marginX, y);
            hourCaption.Size = new Size(fieldW, captionH);
            minuteCaption.Location = new Point(marginX + fieldW + fieldGap, y);
            minuteCaption.Size = new Size(fieldW, captionH);

            _hours.Location = new Point(marginX, fieldTop);
            _hours.Size = new Size(fieldW, fieldH);
            colon.Location = new Point(marginX + fieldW, fieldTop);
            colon.Size = new Size(fieldGap, fieldH);
            _minutes.Location = new Point(marginX + fieldW + fieldGap, fieldTop);
            _minutes.Size = new Size(fieldW, fieldH);

            y = fieldTop + fieldH + S(12);

            int panelPad = S(12);
            int mainH = _previewMainFont.Height;
            int subH = _previewSubFont.Height;
            int panelH = panelPad + mainH + S(4) + subH + panelPad;
            previewPanel.Location = new Point(marginX, y);
            previewPanel.Size = new Size(contentW, panelH);
            _previewMain.Location = new Point(S(14), panelPad);
            _previewMain.Size = new Size(contentW - S(28), mainH);
            _previewSub.Location = new Point(S(14), panelPad + mainH + S(4));
            _previewSub.Size = new Size(contentW - S(28), subH);
            y += panelH + S(10);

            int stepPad = S(14);
            int stepBackW = Math.Max(S(54), TextRenderer.MeasureText(stepBackText, Font).Width + stepPad);
            int stepForwardW = Math.Max(S(54), TextRenderer.MeasureText(stepForwardText, Font).Width + stepPad);
            int sliderGap = S(8);
            int sliderW = contentW - stepBackW - stepForwardW - sliderGap * 2;
            int sliderH = Math.Max(S(30), Font.Height + S(14));

            _stepBack.Location = new Point(marginX, y);
            _stepBack.Size = new Size(stepBackW, sliderH);
            _slider.Location = new Point(marginX + stepBackW + sliderGap, y);
            _slider.Size = new Size(sliderW, sliderH);
            _stepForward.Location = new Point(marginX + contentW - stepForwardW, y);
            _stepForward.Size = new Size(stepForwardW, sliderH);
            y += sliderH;

            if (!_absolute)
            {
                string[] chipKeys = new string[] { "m30", "h1", "h2", "h3" };
                int[] minutesList = new int[] { 30, 60, 120, 180 };
                _chipButtons = new Button[minutesList.Length];
                _chipMinutes = new int[minutesList.Length];
                int chipGap = S(8);
                int chipH = Math.Max(S(28), Font.Height + S(12));
                int[] widths = new int[minutesList.Length];
                int totalW = 0;

                for (int i = 0; i < minutesList.Length; i++)
                {
                    int preset = minutesList[i];
                    string text = Loc.T(chipKeys[i]);
                    Button chip = MakeFlatButton(text, InputColor, NeutralHover, NeutralDown);
                    chip.AutoEllipsis = true;
                    chip.Click += delegate { ApplyRelativeTotal(preset); };
                    _chipButtons[i] = chip;
                    _chipMinutes[i] = preset;
                    widths[i] = Math.Max(S(44), TextRenderer.MeasureText(text, Font).Width + S(18));
                    totalW += widths[i];
                    controls.Add(chip);
                }
                totalW += chipGap * (minutesList.Length - 1);

                if (totalW > contentW)
                {
                    int available = Math.Max(1, contentW - chipGap * (minutesList.Length - 1));
                    int sum = 0;
                    for (int i = 0; i < widths.Length; i++) sum += widths[i];
                    int used = 0;
                    for (int i = 0; i < widths.Length; i++)
                    {
                        int w;
                        if (i == widths.Length - 1)
                            w = Math.Max(1, available - used);
                        else
                            w = Math.Max(1, widths[i] * available / sum);
                        widths[i] = w;
                        used += w;
                    }
                }

                y += S(8);
                int x = marginX;
                for (int i = 0; i < _chipButtons.Length; i++)
                {
                    _chipButtons[i].Location = new Point(x, y);
                    _chipButtons[i].Size = new Size(widths[i], chipH);
                    x += widths[i] + chipGap;
                }
                y += chipH;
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
                if (onRememberChanged != null)
                    _remember.CheckedChanged += delegate { onRememberChanged(_remember.Checked); };

                y += S(10);
                int rememberH = Math.Max(S(24), Font.Height + S(8));
                _remember.Location = new Point(marginX, y);
                _remember.Size = new Size(contentW, rememberH);
                y += rememberH;
                _remember.TabIndex = 9;
                controls.Add(_remember);
            }

            y += S(14);
            int buttonPad = S(28);
            int buttonH = Math.Max(S(34), Font.Height + S(16));
            int okW = Math.Max(S(96), TextRenderer.MeasureText(okText, Font).Width + buttonPad);
            int cancelW = Math.Max(S(96), TextRenderer.MeasureText(cancelText, Font).Width + buttonPad);
            int buttonGap = S(8);
            int cancelX = marginX + contentW - cancelW;
            int okX = cancelX - buttonGap - okW;

            _ok.Location = new Point(okX, y);
            _ok.Size = new Size(okW, buttonH);
            _cancel.Location = new Point(cancelX, y);
            _cancel.Size = new Size(cancelW, buttonH);
            y += buttonH + S(16);

            hourCaption.TabIndex = 0;
            _hours.TabIndex = 0;
            _minutes.TabIndex = 1;
            colon.TabIndex = 2;
            previewPanel.TabIndex = 3;
            _stepBack.TabIndex = 2;
            _slider.TabIndex = 3;
            _stepForward.TabIndex = 4;
            if (_chipButtons.Length > 0)
            {
                for (int i = 0; i < _chipButtons.Length; i++)
                    _chipButtons[i].TabIndex = 5 + i;
            }
            _ok.TabIndex = 10;
            _cancel.TabIndex = 11;

            controls.Add(hourCaption);
            controls.Add(minuteCaption);
            controls.Add(_hours);
            controls.Add(colon);
            controls.Add(_minutes);
            controls.Add(previewPanel);
            controls.Add(_stepBack);
            controls.Add(_slider);
            controls.Add(_stepForward);
            controls.Add(_ok);
            controls.Add(_cancel);
            Controls.AddRange(controls.ToArray());

            AcceptButton = _ok;
            CancelButton = _cancel;

            WireSpin(_hours);
            WireSpin(_minutes);

            _slider.ValueChanged += delegate
            {
                if (_updating) return;
                int total = _slider.Value * 10;
                _updating = true;
                try
                {
                    if (_absolute)
                    {
                        int clock = total % 1440;
                        _hours.Value = clock / 60;
                        _minutes.Value = clock % 60;
                    }
                    else
                    {
                        _hours.Value = total / 60;
                        _minutes.Value = total % 60;
                    }
                }
                finally { _updating = false; }
                UpdatePreview();
            };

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
                if (_absolute)
                {
                    DateTime target = _now.AddMinutes((double)initialMinutes);
                    int clock = SnapToTen(target.Hour * 60 + target.Minute) % 1440;
                    _hours.Value = clock / 60;
                    _minutes.Value = clock % 60;
                    _slider.Value = clock / 10;
                }
                else
                {
                    int total = SnapToTen(initialMinutes);
                    _hours.Value = total / 60;
                    _minutes.Value = total % 60;
                    _slider.Value = total / 10;
                }
            }
            finally { _updating = false; }

            ClientSize = new Size(dialogW, y);
            UpdatePreview();
        }

        // Round to the nearest 10 minutes, clamped to [0, 24h].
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
            int value = (int)spin.Value;
            return Math.Max(min, Math.Min(max, value));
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

        private void Commit()
        {
            _updating = true;
            try
            {
                if (_absolute)
                {
                    int clock = ClockMinutes();
                    _hours.Value = clock / 60;
                    _minutes.Value = clock % 60;
                    _slider.Value = clock / 10;
                }
                else
                {
                    int total = SnapToTen(RawTotal());
                    _hours.Value = total / 60;
                    _minutes.Value = total % 60;
                    _slider.Value = total / 10;
                }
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
            if (_absolute)
            {
                int clock = (ClockMinutes() + deltaMinutes + 1440) % 1440;
                _updating = true;
                try
                {
                    _hours.Value = clock / 60;
                    _minutes.Value = clock % 60;
                    _slider.Value = clock / 10;
                }
                finally { _updating = false; }
                UpdatePreview();
            }
            else
            {
                ApplyRelativeTotal(DurationMinutes + deltaMinutes);
            }
        }

        private void ApplyRelativeTotal(int totalMinutes)
        {
            int total = SnapToTen(totalMinutes);
            _updating = true;
            try
            {
                _hours.Value = total / 60;
                _minutes.Value = total % 60;
                _slider.Value = total / 10;
            }
            finally { _updating = false; }
            UpdatePreview();
        }

        private void OnFieldsChanged()
        {
            if (_updating) return;
            _updating = true;
            try
            {
                int value;
                if (_absolute)
                    value = ClockMinutes() / 10;
                else
                    value = SnapToTen(RawTotal()) / 10;
                value = Math.Max(_slider.Minimum, Math.Min(_slider.Maximum, value));
                if (_slider.Value != value) _slider.Value = value;
            }
            finally { _updating = false; }
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            if (_absolute)
            {
                DateTime target = ClockTime;
                string time = target.ToString("HH:mm", CultureInfo.InvariantCulture);
                bool isToday = target.Date == _now.Date;
                _previewMain.Text = Loc.T(isToday ? "previewToday" : "previewTomorrow", time);
                int offset = Math.Max(0, (int)Math.Round((target - _now).TotalMinutes));
                _previewSub.Text = Loc.T("previewIn", FormatDuration(offset));
            }
            else
            {
                int total = SnapToTen(RawTotal());
                _previewMain.Text = FormatDuration(total);
                string time = _now.AddMinutes((double)total)
                    .ToString("HH:mm", CultureInfo.InvariantCulture);
                _previewSub.Text = Loc.T("previewAt", time);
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
            if (_chipButtons == null || _chipButtons.Length == 0) return;
            int current = _absolute ? -1 : SnapToTen(RawTotal());
            for (int i = 0; i < _chipButtons.Length; i++)
            {
                Button chip = _chipButtons[i];
                bool selected = !_absolute && current == _chipMinutes[i];
                chip.BackColor = selected ? AccentColor : InputColor;
                chip.FlatAppearance.MouseOverBackColor = selected ? AccentHover : NeutralHover;
                chip.FlatAppearance.MouseDownBackColor = selected ? AccentDown : NeutralDown;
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
            spin.Width = S(132);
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
                if (_previewMainFont != null)
                {
                    _previewMainFont.Dispose();
                    _previewMainFont = null;
                }
                if (_previewSubFont != null)
                {
                    _previewSubFont.Dispose();
                    _previewSubFont = null;
                }
            }
        }
    }
}
