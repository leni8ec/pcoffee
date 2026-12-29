using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Pcoffee
{
    internal sealed class WatchedProgramsForm : Form
    {
        private readonly ListView _list;
        private readonly Button _removeButton;
        private readonly Button _clearButton;
        private List<string> _paths = new List<string>();

        public List<string> Paths
        {
            get { return new List<string>(_paths); }
        }

        public WatchedProgramsForm(IEnumerable<string> paths)
        {
            if (paths != null)
                foreach (string path in paths) _paths = WatchedPrograms.AddPath(_paths, path);

            Text = Loc.T("watchedTitle");
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(820, 480);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9F);
            WindowPlacement.Restore(this, "watched", null);
            FormClosing += delegate { WindowPlacement.Save(this, "watched"); };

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
                Text = Loc.T("watchedHint"),
                AutoSize = true,
                MaximumSize = new Size(790, 0),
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
            _list.Columns.Add(Loc.T("watchedProgram"), 190);
            _list.Columns.Add(Loc.T("watchedStatus"), 110);
            _list.Columns.Add(Loc.T("watchedPath"), 480);
            _list.SelectedIndexChanged += delegate { UpdateButtonState(); };
            root.Controls.Add(_list, 0, 1);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft
            };
            var ok = new Button { Text = Loc.T("ok"), AutoSize = true, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = Loc.T("cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
            _removeButton = new Button { Text = Loc.T("watchedRemove"), AutoSize = true };
            _clearButton = new Button { Text = Loc.T("watchedClearAll"), AutoSize = true };
            var add = new Button { Text = Loc.T("watchedAdd"), AutoSize = true };
            add.Click += delegate { AddFromRunning(); };
            _removeButton.Click += delegate { RemoveSelected(); };
            _clearButton.Click += delegate
            {
                _paths.Clear();
                RefreshList();
            };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(_removeButton);
            buttons.Controls.Add(_clearButton);
            buttons.Controls.Add(add);
            root.Controls.Add(buttons, 0, 2);

            Controls.Add(root);
            AcceptButton = ok;
            CancelButton = cancel;

            RefreshList();
        }

        private void RefreshList()
        {
            List<WatchedStatus> statuses = WatchedPrograms.Check(_paths);
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (WatchedStatus status in statuses)
            {
                var item = new ListViewItem(status.Name);
                item.SubItems.Add(Loc.T(status.Running ? "watchedRunning" : "watchedNotRunning"));
                item.SubItems.Add(status.Path);
                item.Tag = status.Path;
                _list.Items.Add(item);
            }
            _list.EndUpdate();
            UpdateButtonState();
        }

        private void UpdateButtonState()
        {
            _removeButton.Enabled = _list.SelectedItems.Count > 0;
            _clearButton.Enabled = _paths.Count > 0;
        }

        private void AddFromRunning()
        {
            using (var picker = new ProcessPickerForm(this))
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                _paths = WatchedPrograms.AddPath(_paths, picker.SelectedPath);
                RefreshList();
            }
        }

        private void RemoveSelected()
        {
            if (_list.SelectedItems.Count == 0) return;
            string path = _list.SelectedItems[0].Tag as string;
            _paths = WatchedPrograms.RemovePath(_paths, path);
            RefreshList();
        }
    }
}
