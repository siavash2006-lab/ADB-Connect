namespace ADB_Connect;
public partial class Form1
{
    private readonly Dictionary<string, string> _appVersions = new(StringComparer.Ordinal);
    private readonly HashSet<string> _selectedApps = new(StringComparer.Ordinal);
    private readonly CheckBox _batchApps = new() { Text = "Batch actions", AutoSize = true };
    private readonly Button _sendFile = new() { Text = "Send file…" };
    private bool _fillingApps;
    private ContextMenuStrip? _appRowMenu;
    private void InitializeAppTable()
    {
        var table = checkedListBox1;
        table.AllowUserToAddRows = table.AllowUserToDeleteRows = table.AllowUserToResizeRows = false;
        table.RowHeadersVisible = false; table.AutoGenerateColumns = false; table.MultiSelect = false;
        table.SelectionMode = DataGridViewSelectionMode.FullRowSelect; table.EditMode = DataGridViewEditMode.EditOnEnter;
        table.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Selected", HeaderText = "", Width = 28, Visible = false, SortMode = DataGridViewColumnSortMode.NotSortable });
        table.Columns.Add(new DataGridViewTextBoxColumn { Name = "Package", HeaderText = "Package", ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 160 });
        table.Columns.Add(new DataGridViewTextBoxColumn { Name = "Version", HeaderText = "Version", ReadOnly = true, Width = 112 });
        table.Columns.Add(new DataGridViewButtonColumn { Name = "More", HeaderText = "", Text = "⋮", UseColumnTextForButtonValue = true, Width = 34, FlatStyle = FlatStyle.Flat, ReadOnly = true });
        table.RowTemplate.Height = 27; table.ColumnHeadersHeight = 28;
        table.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        table.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        table.CurrentCellDirtyStateChanged += (_, _) => { if (table.IsCurrentCellDirty) table.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        table.CellValueChanged += (_, e) =>
        {
            if (_fillingApps || e.RowIndex < 0 || e.ColumnIndex != 0) return;
            var row = table.Rows[e.RowIndex]; if (row.Tag is not string package) return;
            if (row.Cells[0].Value is true) _selectedApps.Add(package); else _selectedApps.Remove(package);
            _batchApps.Text = $"Batch ({_selectedApps.Count})";
        };
        table.CellContentClick += (_, e) =>
        {
            if (e.RowIndex < 0 || table.Columns[e.ColumnIndex].Name != "More" || table.Rows[e.RowIndex].Tag is not string package) return;
            _appRowMenu?.Dispose(); var menu = new ContextMenuStrip(); _appRowMenu = menu;
            void Action(string title, string op) => menu.Items.Add(title, null, async (_, _) => await RunUiOperationAsync(() => RunPackageOperationAsync(op, new[] { package })));
            Action("Run", "start"); Action("Uninstall", "uninstall"); Action("Stop", "stop");
            menu.Items.Add(new ToolStripSeparator()); menu.Items.Add("Get APK…", null, async (_, _) => await RunUiOperationAsync(() => ExportApkAsync(package)));
            menu.Closed += (_, _) =>
            {
                if (_appRowMenu == menu) _appRowMenu = null;
                // ToolStrip completes native visibility handling after Closed is raised.
                if (table.IsHandleCreated && !table.IsDisposed) table.BeginInvoke((Action)menu.Dispose);
            };
            AppTheme.Apply(menu);
            Rectangle bounds = table.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, true); menu.Show(table, new Point(bounds.Left, bounds.Bottom));
        };
        _batchApps.SetBounds(366, 13, 135, 24);
        _sendFile.SetBounds(238, 10, 118, 28);
        btnInstallApk.SetBounds(8, 10, 109, 28); btnPackageList.SetBounds(123, 10, 109, 28);
        btnStartApp.SetBounds(302, 43, 86, 26); btnStopApp.SetBounds(394, 43, 86, 26); btnUninstall.SetBounds(486, 43, 92, 26);
        tabPage2.Controls.Add(_batchApps); tabPage2.Controls.Add(_sendFile);
        void Batch()
        {
            table.Columns[0].Visible = _batchApps.Checked;
            btnStartApp.Visible = btnStopApp.Visible = btnUninstall.Visible = _batchApps.Checked;
            if (!_batchApps.Checked) { _selectedApps.Clear(); foreach (DataGridViewRow row in table.Rows) row.Cells[0].Value = false; }
            _batchApps.Text = _batchApps.Checked ? $"Batch ({_selectedApps.Count})" : "Batch actions";
        }
        _batchApps.CheckedChanged += (_, _) => Batch(); Batch();
        _sendFile.Click += async (_, _) => await RunUiOperationAsync(SendFileAsync);
        Disposed += (_, _) => _appRowMenu?.Dispose();
    }
    private async Task LoadAppVersionsAsync()
    {
        _appVersions.Clear();
        var run = CaptureDeviceCommand();
        var bulk = await run("dumpsys package packages | grep -E '^ *Package \\[|^ *versionName=|^ *versionCode='", 60000, OperationToken);
        if (bulk.Code == 0)
            foreach (var pair in AppInventory.Versions(bulk.Output)) _appVersions[pair.Key] = pair.Value;
        // Fallback for firmware whose package dump does not support a bulk query.
        foreach (string package in _allPackagesList)
        {
            if (_appVersions.ContainsKey(package)) continue;
            OperationToken.ThrowIfCancellationRequested();
            var r = await run("dumpsys package " + SerialShell.Quote(package) + " | grep -E '^ *Package \\[|^ *versionName=|^ *versionCode='", 15000, OperationToken);
            string? version = r.Code == 0 ? AppInventory.SingleVersion(r.Output) : null;
            if (version != null) _appVersions[package] = version;
            else if (r.Code == 127 || r.Output.Contains("permission", StringComparison.OrdinalIgnoreCase) || r.Output.Contains("not found", StringComparison.OrdinalIgnoreCase)) break;
        }
    }
    private void FillAppTable()
    {
        _fillingApps = true; checkedListBox1.SuspendLayout();
        try
        {
            checkedListBox1.Rows.Clear();
            string search = txbSearchPackages.Text.Trim();
            foreach (string package in _allPackagesList.Where(p => p.Contains(search, StringComparison.OrdinalIgnoreCase)))
            {
                int i = checkedListBox1.Rows.Add(_selectedApps.Contains(package), package, _appVersions.GetValueOrDefault(package, "Unavailable"));
                checkedListBox1.Rows[i].Tag = package;
            }
        }
        finally { checkedListBox1.ResumeLayout(); _fillingApps = false; }
    }
}
