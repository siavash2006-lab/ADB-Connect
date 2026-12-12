namespace ADB_Connect;
internal sealed class DeviceFolderDialog : Form
{
    private readonly TextBox _path = new() { Dock = DockStyle.Fill };
    private readonly ListBox _folders = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 40, AutoEllipsis = true };
    private readonly CancellationTokenSource _stop;
    private readonly DeviceFiles _files;
    private Task? _loading;
    private bool _canClose;
    private bool _validPath;
    internal string SelectedPath { get; private set; } = "/sdcard/Download";
    internal DeviceFolderDialog(DeviceFiles files, CancellationToken token)
    {
        _files = files; _stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        Text = "Choose device folder"; Size = new(510, 420); MinimumSize = new(430, 300); StartPosition = FormStartPosition.CenterParent;
        var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 34, ColumnCount = 3 };
        top.ColumnStyles.Add(new(SizeType.Percent, 100)); top.ColumnStyles.Add(new(SizeType.Absolute, 72)); top.ColumnStyles.Add(new(SizeType.Absolute, 55));
        var go = new Button { Text = "Open", Dock = DockStyle.Fill }; var up = new Button { Text = "Up", Dock = DockStyle.Fill };
        top.Controls.Add(_path); top.Controls.Add(go); top.Controls.Add(up);
        _path.Text = SelectedPath;
        var choose = new Button { Text = "Use this folder", Dock = DockStyle.Bottom, Height = 32 };
        var root = new Panel { Dock = DockStyle.Fill, Padding = new(12) }; Controls.Add(root);
        root.Controls.Add(_folders); root.Controls.Add(top); root.Controls.Add(_status); root.Controls.Add(choose);
        async Task Open(string path)
        {
            go.Enabled = up.Enabled = choose.Enabled = _folders.Enabled = false;
            _validPath = false;
            try
            {
                path = DeviceFiles.PathName(path); _status.Text = "Reading device folders…";
                var folders = await _files.Directories(path, _stop.Token);
                if (IsDisposed || _stop.IsCancellationRequested) return;
                _folders.Items.Clear(); _folders.Items.AddRange(folders); SelectedPath = path; _path.Text = path; _validPath = true;
                _status.Text = "Select a folder to open it, or use the current path.";
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!IsDisposed) _status.Text = ex.Message; }
            finally { if (!IsDisposed) go.Enabled = up.Enabled = choose.Enabled = _folders.Enabled = true; }
        }
        void LoadPath(string path) { if (_loading is not { IsCompleted: false }) _loading = Open(path); }
        go.Click += (_, _) => LoadPath(_path.Text);
        up.Click += (_, _) => { string value = _path.Text.TrimEnd('/'); int last = value.LastIndexOf('/'); LoadPath(last <= 0 ? "/" : value[..last]); };
        _folders.DoubleClick += (_, _) => { if (_folders.SelectedItem is string path) LoadPath(path); };
        _path.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadPath(_path.Text); } };
        choose.Click += async (_, _) =>
        {
            LoadPath(_path.Text); if (_loading != null) await _loading;
            if (!_stop.IsCancellationRequested && _validPath && _path.Text == SelectedPath) { DialogResult = DialogResult.OK; Close(); }
        };
        Shown += (_, _) => LoadPath(_path.Text);
        FormClosing += async (_, e) =>
        {
            if (_canClose || _loading is not { IsCompleted: false }) return;
            e.Cancel = true; _stop.Cancel(); await _loading; _canClose = true; Close();
        };
        Disposed += (_, _) => { _stop.Cancel(); _stop.Dispose(); }; AppTheme.Attach(this);
    }
}
