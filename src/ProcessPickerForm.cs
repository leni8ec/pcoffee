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

        public ProcessPickerForm()
        {
            Text = Loc.T("processPickerTitle");
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(860, 480);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9F);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(8)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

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
            root.Controls.Add(_list, 0, 0);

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
            root.Controls.Add(buttons, 0, 1);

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
