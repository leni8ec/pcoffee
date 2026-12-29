using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Pcoffee
{
    internal sealed class ProcessPickerForm : Form
    {
        private readonly ListView _list;
        private readonly List<RunningProcessInfo> _processes;

        public string SelectedPath { get; private set; }

        public ProcessPickerForm(Form owner)
        {
            Text = Loc.T("processPickerTitle");
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(860, 520);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9F);
            WindowPlacement.Restore(this, "picker", owner);
            FormClosing += delegate { WindowPlacement.Save(this, "picker"); };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(8)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var hint = new Label
            {
                Text = Loc.T("processPickerHint"),
                AutoSize = true,
                MaximumSize = new Size(830, 0),
                Margin = new Padding(3, 3, 3, 8)
            };
            root.Controls.Add(hint, 0, 0);

            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            _list.Columns.Add(Loc.T("processPickerProcess"), 200);
            _list.Columns.Add(Loc.T("watchedPath"), 600);
            _list.DoubleClick += delegate { AcceptSelection(); };
            root.Controls.Add(_list, 0, 1);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft
            };
            var ok = new Button { Text = Loc.T("processPickerAdd"), AutoSize = true };
            var cancel = new Button { Text = Loc.T("cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
            ok.Click += delegate { AcceptSelection(); };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            root.Controls.Add(buttons, 0, 2);

            Controls.Add(root);
            AcceptButton = ok;
            CancelButton = cancel;

            _processes = WatchedPrograms.RunningProcesses();
            _list.BeginUpdate();
            foreach (RunningProcessInfo process in _processes)
            {
                var item = new ListViewItem(process.Name);
                item.SubItems.Add(process.Path);
                item.Tag = process.Path;
                _list.Items.Add(item);
            }
            _list.EndUpdate();
        }

        private void AcceptSelection()
        {
            if (_list.SelectedItems.Count == 0)
            {
                MessageBox.Show(Loc.T("processPickerSelect"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SelectedPath = _list.SelectedItems[0].Tag as string;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
