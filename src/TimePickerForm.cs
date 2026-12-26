using System;
using System.Drawing;
using System.Windows.Forms;

namespace Pcoffee
{
    // Compact dark time picker: typed numbers, auto-advance, Enter, 10-minute slider.
    internal sealed class TimePickerForm : Form
    {
        private readonly NumericUpDown _hours;
        private readonly NumericUpDown _minutes;
        private readonly TrackBar _slider;
        private readonly CheckBox _remember;
        private readonly bool _absolute;
        private readonly DateTime _now;
        private bool _updating;

        public bool RememberChecked { get { return _remember != null && _remember.Checked; } }
        public int DurationMinutes { get { return (int)(_hours.Value * 60 + _minutes.Value); } }

        public DateTime ClockTime
        {
            get
            {
                DateTime t = _now.Date.AddHours((double)_hours.Value).AddMinutes((double)_minutes.Value);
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
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(340, showRemember ? 240 : 210);
            BackColor = Color.FromArgb(32, 32, 32);
            ForeColor = Color.FromArgb(240, 240, 240);

            var hLabel = new Label { Text = hourLabel, Location = new Point(20, 18), Size = new Size(130, 22), ForeColor = ForeColor };
            var mLabel = new Label { Text = minuteLabel, Location = new Point(180, 18), Size = new Size(130, 22), ForeColor = ForeColor };
            _hours = MakeSpin(0, 0, 23, new Point(20, 44));
            _minutes = MakeSpin(0, 0, 59, new Point(180, 44));
            WireSpin(_hours);
            WireSpin(_minutes);

            _slider = new TrackBar
            {
                Location = new Point(20, 92),
                Size = new Size(300, 44),
                Minimum = 0,
                Maximum = 144, // 24 hours, 10-minute steps
                TickFrequency = 6,
                SmallChange = 1,
                LargeChange = 1,
                BackColor = BackColor,
                ForeColor = ForeColor
            };
            _slider.ValueChanged += delegate
            {
                if (_updating) return;
                SetTotal(_slider.Value * 10);
            };

            int y = showRemember ? 144 : 152;
            if (showRemember)
            {
                _remember = new CheckBox
                {
                    Text = rememberLabel,
                    Location = new Point(20, y),
                    Size = new Size(300, 24),
                    Checked = rememberChecked,
                    FlatStyle = FlatStyle.Flat,
                    ForeColor = ForeColor,
                    BackColor = BackColor
                };
                if (onRememberChanged != null)
                    _remember.CheckedChanged += delegate { onRememberChanged(_remember.Checked); };
                y += 38;
            }

            var ok = MakeButton("OK", new Point(150, y), true);
            var cancel = MakeButton("Cancel", new Point(228, y), false);
            ok.Click += delegate { Commit(); DialogResult = DialogResult.OK; Close(); };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.AddRange(new Control[] { hLabel, mLabel, _hours, _minutes, _slider, ok, cancel });
            if (_remember != null) Controls.Add(_remember);
            AcceptButton = ok;
            CancelButton = cancel;

            SetTotal(initialMinutes);
        }

        // Round to the nearest 10 minutes, clamped to the slider's [0, 24h] range.
        private void Commit()
        {
            int total = _absolute ? OffsetFromNow() : (int)(_hours.Value * 60 + _minutes.Value);
            int max = _slider.Maximum * 10;
            int snapped = Math.Max(0, Math.Min(max, ((total + 5) / 10) * 10));
            SetTotal(snapped);
        }

        private NumericUpDown MakeSpin(int value, int min, int max, Point location)
        {
            return new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Min(max, Math.Max(min, value)),
                Location = location,
                Size = new Size(130, 28),
                BackColor = Color.FromArgb(48, 48, 48),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Center
            };
        }

        private void WireSpin(NumericUpDown spin)
        {
            spin.ValueChanged += delegate
            {
                if (_updating) return;
                _updating = true;
                try
                {
                    int total = _absolute ? OffsetFromNow() : (int)(_hours.Value * 60 + _minutes.Value);
                    _slider.Value = Math.Max(0, Math.Min(_slider.Maximum, (total + 5) / 10));
                }
                finally { _updating = false; }
            };
            spin.KeyUp += delegate(object sender, KeyEventArgs e)
            {
                if (spin == _hours && spin.Text.Length >= 2 && e.KeyCode != Keys.Enter)
                {
                    _minutes.Focus();
                    _minutes.Select(0, _minutes.Text.Length);
                }
            };
            spin.KeyPress += delegate(object sender, KeyPressEventArgs e)
            {
                if (e.KeyChar == '\r')
                {
                    Commit();
                    DialogResult = DialogResult.OK;
                    Close();
                    e.Handled = true;
                }
            };
        }

        private int OffsetFromNow()
        {
            DateTime t = ClockTime;
            return (int)Math.Round((t - _now).TotalMinutes);
        }

        private void SetTotal(int totalMinutes)
        {
            _updating = true;
            try
            {
                int clamped = Math.Max(0, Math.Min(_slider.Maximum * 10, totalMinutes));
                _slider.Value = clamped / 10;
                if (_absolute)
                {
                    DateTime target = _now.AddMinutes(clamped);
                    _hours.Value = target.Hour;
                    _minutes.Value = target.Minute;
                }
                else
                {
                    _hours.Value = clamped / 60;
                    _minutes.Value = clamped % 60;
                }
            }
            finally { _updating = false; }
        }

        private Button MakeButton(string text, Point location, bool accent)
        {
            return new Button
            {
                Text = text,
                Location = location,
                Size = new Size(72, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = accent ? Color.FromArgb(169, 113, 69) : Color.FromArgb(55, 55, 55),
                ForeColor = Color.White,
                UseVisualStyleBackColor = false
            };
        }
    }
}
