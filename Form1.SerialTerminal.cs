using System.IO.Ports;
using System.Text;
using System.Text.Json;
namespace ADB_Connect;

public partial class Form1
{
    private readonly Panel _terminalWorkspace = new() { Dock = DockStyle.Fill, Padding = new(8) };
    private readonly Panel _terminalSurface = new() { Dock = DockStyle.Fill };
    private readonly SerialConsole _serialOutput = new() { Dock = DockStyle.Fill };
    private readonly SoftComboBox _serialPort = new() { Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly SoftComboBox _serialBaud = new() { Width = 105 };
    private readonly SoftComboBox _serialProfile = new() { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _serialConnect = new() { Text = "Connect", Width = 100 };
    private readonly CheckBox _serialLog = new() { Text = "Record RX log", AutoSize = true };
    private readonly CheckBox _serialPause = new() { Text = "Pause display", AutoSize = true };
    private readonly Label _terminalStatus = new() { Dock = DockStyle.Bottom, Height = 22, AutoEllipsis = true, Text = "ADB terminal" };
    private readonly Button _terminalDetach = new() { Text = "↗", Width = 38, AccessibleName = "Open terminal in separate window" };
    private readonly Button _serialRefresh = new() { Text = "Refresh", Width = 76 };
    private readonly Button _serialSettingsButton = new() { Text = "Settings…", Width = 90 };
    private FlowLayoutPanel _serialBar = null!, _serialProfilesBar = null!;
    private TabPage _terminalPage = null!;
    private Form? _terminalWindow;
    private SerialSession? _serialSession;
    private SerialSettings _serialSettings = new();
    private List<SerialSettings> _serialProfiles = new();
    private bool _serialBusy, _serialDisconnecting;
    private bool SerialMode => _connectionMode.SelectedIndex == 1;
    private bool SerialActive => _serialBusy || _serialSession != null;
    private static string TerminalBoundsFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ADB Connect", "terminal-window.json");

    private static FlowLayoutPanel TerminalRow(int height) => new() { Dock = DockStyle.Top, Height = height, WrapContents = false, Padding = new(0, 3, 0, 0) };
    private void BuildTerminalWorkspace()
    {
        _terminalPage = new("Terminal"); tabControl1.TabPages.Add(_terminalPage); tabControl1.ItemSize = new(116, 32);
        _terminalPage.Controls.Add(_terminalWorkspace);
        _terminalMode.Items.AddRange(new object[] { "Shell", "ADB" }); _terminalMode.Width = 138;
        var top = TerminalRow(34); top.Controls.AddRange(new Control[] { _terminalMode, _terminalDetach });
        _serialBaud.Items.AddRange(new object[] { "9600", "19200", "38400", "57600", "115200", "230400", "460800", "921600", "1500000" });
        _serialBar = TerminalRow(34);
        _serialBar.Controls.AddRange(new Control[] { new Label { Text = "Port", Width = 30, Padding = new(0, 4, 0, 0) }, _serialPort, _serialRefresh,
            new Label { Text = "Baud", Width = 35, Padding = new(0, 4, 0, 0) }, _serialBaud, _serialConnect });
        _serialProfilesBar = TerminalRow(34); _serialProfilesBar.Controls.AddRange(new Control[] { new Label { Text = "Profile", Width = 45, Padding = new(0, 4, 0, 0) }, _serialProfile, _serialSettingsButton, _serialLog });
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 64, WrapContents = true };
        var clear = new Button { Text = "Clear", Width = 65 };
        var save = new Button { Text = "Save output…", Width = 108 };
        var findText = new TextBox { Width = 120, PlaceholderText = "Find text" };
        var find = new Button { Text = "Find", Width = 55 };
        bottom.Controls.AddRange(new Control[] { _terminalStop, clear, save, _serialPause, findText, find });
        _terminalStop.Width = 65;
        _terminalOutput.Dock = DockStyle.Fill; _terminalSurface.Controls.AddRange(new Control[] { _terminalOutput, _serialOutput });
        _terminalWorkspace.Controls.Add(_terminalSurface);
        _terminalWorkspace.Controls.Add(bottom); _terminalWorkspace.Controls.Add(_terminalStatus);
        _terminalWorkspace.Controls.Add(_serialProfilesBar); _terminalWorkspace.Controls.Add(_serialBar); _terminalWorkspace.Controls.Add(top);
        _terminalMode.SelectedIndexChanged += (_, _) =>
        {
            while (_terminalPending.TryDequeue(out var pending)) _terminalOutput.AppendOutput(pending);
            if (!SerialMode) _terminalOutput.ChangePrompt(_terminalMode.SelectedIndex == 0 ? "shell> " : "adb> ");
            _serialOutput.Visible = SerialMode; _terminalOutput.Visible = !SerialMode;
            _serialBar.Visible = _serialProfilesBar.Visible = _serialPause.Visible = SerialMode;
            UpdateTerminalControls();
        };
        _terminalMode.SelectedIndex = 0;
        clear.Click += (_, _) => { if (SerialMode) _serialOutput.ClearScreen(); else { while (_terminalPending.TryDequeue(out _)) { } _terminalOutput.ClearConsole(); } };
        save.Click += (_, _) =>
        {
            using var dialog = new SaveFileDialog { Filter = "Text (*.txt)|*.txt", FileName = SerialMode ? "Serial-Terminal.txt" : "ADB-Terminal.txt" };
            if (dialog.ShowDialog(TerminalOwner) == DialogResult.OK)
                try { File.WriteAllText(dialog.FileName, SerialMode ? _serialOutput.Transcript : _terminalOutput.Text, Encoding.UTF8); }
                catch (Exception ex) { AppDialog.Show(TerminalOwner, ex.Message, "Save output"); }
        };
        find.Click += (_, _) =>
        {
            RichTextBox console = SerialMode ? _serialOutput : _terminalOutput;
            if (findText.Text.Length == 0) return;
            int start = Math.Min(console.TextLength, console.SelectionStart + console.SelectionLength);
            int at = console.Find(findText.Text, start, RichTextBoxFinds.None);
            if (at < 0) at = console.Find(findText.Text, 0, RichTextBoxFinds.None);
            if (at >= 0) { console.Focus(); console.ScrollToCaret(); }
        };
        _terminalDetach.Click += async (_, _) => { if (SerialMode && !_temperatureTask.IsCompleted) await _temperatureTask; if (_terminalWindow == null) DetachTerminal(); else DockTerminal(); };
        _serialPause.CheckedChanged += (_, _) => { _serialOutput.Paused = _serialPause.Checked; _serialOutput.Render(); };
        _serialRefresh.Click += (_, _) => RefreshSerialPorts();
        _serialConnect.Click += async (_, _) => { if (_serialSession != null) await DisconnectSerialAsync(); else await ConnectSerialAsync(); };
        _serialSettingsButton.Click += (_, _) => EditSerialSettings();
        _serialProfiles = SerialProfiles.Load(); if (_serialProfiles.Count > 0) _serialSettings = _serialProfiles[0] with { };
        PopulateSerialProfiles(); ApplySerialSettings(); RefreshSerialPorts();
        _serialProfile.SelectedIndexChanged += (_, _) =>
        { if (_serialProfile.SelectedIndex >= 0 && !SerialActive) { _serialSettings = _serialProfiles[_serialProfile.SelectedIndex] with { }; ApplySerialSettings(); RefreshSerialPorts(); } };
        _serialOutput.InputSent += SendSerialInput;
        Disposed += (_, _) => { if (_serialSession != null) _ = _serialSession.StopAsync(); _terminalWindow?.Dispose(); };
    }
    private Form TerminalOwner => _terminalWindow ?? this;
    private void ApplySerialSettings() { _serialBaud.Text = _serialSettings.Baud.ToString(); _serialPort.SelectedItem = _serialSettings.Port; }
    private void PopulateSerialProfiles()
    {
        _serialProfile.Items.Clear(); foreach (var s in _serialProfiles) _serialProfile.Items.Add(s.Name);
        _serialProfile.SelectedIndex = _serialProfiles.FindIndex(s => s.Name == _serialSettings.Name);
    }
    private void RefreshSerialPorts()
    {
        string previous = _serialPort.Text.Length > 0 ? _serialPort.Text : _serialSettings.Port;
        try
        {
            _serialPort.Items.Clear(); _serialPort.Items.AddRange(SerialPort.GetPortNames().Distinct().OrderBy(x => int.TryParse(x.AsSpan(3), out int n) ? n : int.MaxValue).ToArray());
            if (_serialPort.Items.Contains(previous)) _serialPort.SelectedItem = previous;
            else if (_serialPort.Items.Count > 0) _serialPort.SelectedIndex = 0;
            if (SerialMode && !SerialActive) _terminalStatus.Text = _serialPort.Items.Count == 0 ? "No COM ports found. Connect a serial adapter and Refresh." : "Serial · Disconnected";
        }
        catch (Exception ex) { _terminalStatus.Text = "Cannot enumerate COM ports: " + ex.Message; }
    }
    private SerialSettings CurrentSerialSettings()
    {
        if (!int.TryParse(_serialBaud.Text, out int baud)) throw new ArgumentException("Enter a valid baud rate.");
        return _serialSettings with { Port = _serialPort.Text, Baud = baud };
    }
    private void EditSerialSettings()
    {
        try
        {
            using var dialog = new SerialSettingsDialog(CurrentSerialSettings());
            if (dialog.ShowDialog(TerminalOwner) != DialogResult.OK) return;
            _serialSettings = dialog.Result;
            int existing = _serialProfiles.FindIndex(s => s.Name.Equals(_serialSettings.Name, StringComparison.OrdinalIgnoreCase));
            if (existing < 0) _serialProfiles.Add(_serialSettings with { }); else _serialProfiles[existing] = _serialSettings with { };
            SerialProfiles.Save(_serialProfiles); PopulateSerialProfiles(); ApplySerialSettings();
        }
        catch (Exception ex) { AppDialog.Show(TerminalOwner, ex.Message, "Serial settings"); }
    }
    private async Task ConnectSerialAsync()
    {
        if (_serialBusy || _closing) return;
        if (_handlingUpdate) { AppDialog.Show(TerminalOwner, "Finish the software update first.", "Serial connection"); return; }
        try
        {
            var settings = CurrentSerialSettings(); settings.Validate(); string? logPath = null;
            if (_serialLog.Checked)
            {
                using var dialog = new SaveFileDialog { Filter = "Raw received data (*.log)|*.log", FileName = $"Serial-{settings.Port}-{DateTime.Now:yyyyMMdd-HHmmss}.log", OverwritePrompt = true };
                if (dialog.ShowDialog(TerminalOwner) != DialogResult.OK) return;
                logPath = dialog.FileName;
                if (File.Exists(logPath)) { AppDialog.Show(TerminalOwner, "Choose a new log filename to preserve existing logs.", "Serial log"); return; }
            }
            _serialBusy = true; _serialSettings = settings;
            var session = new SerialSession(settings, logPath); _serialSession = session; UpdateTerminalControls();
            await session.Opened;
            if (_closing || _serialSession != session) { await session.StopAsync(); return; }
            _serialOutput.ClearScreen(); _serialOutput.EnterSequence = settings.NewLine; _serialOutput.BackspaceSequence = settings.Backspace == "BS" ? "\b" : "\x7f"; _serialOutput.Connected = true;
            int existing = _serialProfiles.FindIndex(s => s.Name == settings.Name);
            if (existing < 0) _serialProfiles.Insert(0, settings with { }); else { _serialProfiles.RemoveAt(existing); _serialProfiles.Insert(0, settings with { }); }
            try { SerialProfiles.Save(_serialProfiles); PopulateSerialProfiles(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { System.Diagnostics.Trace.WriteLine(ex.Message); }
            _serialShell = new SerialShell(session, settings); _serialDevice = new SerialDevice(_serialShell);
            _serialPendingInput = false;
            _selectedApps.Clear(); _appVersions.Clear(); _allPackagesList.Clear(); ApplyFilter();
            _connectedSerial = settings.Port; _isConnected = true;
            _serialBusy = false; UpdateUiByConnectionState(); _serialOutput.Focus();
            _ = ObserveSerialAsync(session);
        }
        catch (Exception ex)
        {
            if (_serialSession != null) await _serialSession.StopAsync();
            _serialSession = null; _serialBusy = false; UpdateTerminalControls();
            if (!_closing) AppDialog.Show(TerminalOwner, ex.Message, "Serial connection");
        }
    }
    private async Task ObserveSerialAsync(SerialSession session)
    {
        await session.Completion;
        if (_closing || IsDisposed || _serialSession != session || _serialDisconnecting) return;
        FlushSerial(); _serialShell?.Dispose(); _serialShell = null; _serialDevice = null;
        _serialSession = null; _serialOutput.Connected = false; _isConnected = false; _connectedSerial = null; UpdateUiByConnectionState();
        if (session.Error != null) AppDialog.Show(TerminalOwner, session.Error, "Serial disconnected");
    }
    private async Task DisconnectSerialAsync()
    {
        var session = _serialSession; if (session == null) return;
        await StopSerialLogAsync();
        _serialDisconnecting = true; _serialBusy = true; _serialOutput.Connected = false; UpdateTerminalControls();
        await session.StopAsync(); FlushSerial();
        _serialShell?.Dispose(); _serialShell = null; _serialDevice = null; _isConnected = false; _connectedSerial = null;
        _serialSession = null; _serialBusy = _serialDisconnecting = false;
        if (!IsDisposed) UpdateUiByConnectionState();
    }
    private void SendSerialInput(string text)
    {
        if (text.Length == 0) return;
        if (text == "\x03" && SerialLogRunning) { _serialLogCancellation?.Cancel(); return; }
        if (text == "\x03" && _canCancelOperation) { _operationCts?.Cancel(); return; }
        if (_operationCts != null || _serialShell?.Busy == true || SerialLogRunning)
        { _terminalStatus.Text = "Finish or stop the active device operation before typing."; return; }
        if (_serialSession?.Send(_serialSettings.TextEncoding.GetBytes(text)) != true) { _terminalStatus.Text = "Serial input buffer full or disconnected. Input was not sent."; return; }
        _serialShell?.ManualInput();
        _serialPendingInput = text == "\x03" || text.EndsWith('\r') || text.EndsWith('\n') ? false : true;
        if (_serialSettings.LocalEcho) _serialOutput.Receive(SerialConsole.EchoText(text));
    }
    private void FlushSerial()
    {
        if (_serialSession == null) return;
        int dropped = Interlocked.Exchange(ref _serialSession.DroppedChunks, 0);
        if (dropped > 0) { _serialOutput.Receive("\r\n[Display overflow: some data skipped; RX log is independent.]\r\n"); _terminalStatus.Text = "Serial display overflow · RX log continues if enabled"; }
        int budget = _serialSession.Completion.IsCompleted ? 256 : 64;
        int count = 0; while (count++ < budget && _serialSession.TryRead(out string text)) _serialOutput.Receive(text);
        _serialOutput.Render();
    }
    private void UpdateTerminalControls()
    {
        bool serial = SerialMode, locked = SerialActive;
        _terminalMode.Enabled = !SerialMode && !_closing && _terminalCancellation == null && !locked;
        _terminalStop.Enabled = !_closing && _terminalCancellation != null;
        _terminalStop.Visible = !serial;
        _serialConnect.Text = _serialSession != null && !_serialBusy ? "Disconnect" : _serialBusy ? "Wait…" : "Connect";
        _serialConnect.Enabled = !_closing && !_serialBusy && _operationCts == null;
        foreach (Control c in new Control[] { _serialPort, _serialBaud, _serialRefresh, _serialProfile, _serialSettingsButton, _serialLog }) c.Enabled = !_closing && !locked && _operationCts == null;
        _terminalDetach.Enabled = !_closing;
        _serialOutput.Enabled = !SerialMode || (_operationCts == null && !_temperatureBusy);
        if (serial) _terminalStatus.Text = _serialSession != null && !_serialBusy ? $"Serial · {_serialSettings.Port} · {_serialSettings.Baud} · Connected" : _serialBusy ? "Serial · Please wait…" : "Serial · Disconnected";
        else _terminalStatus.Text = _terminalCancellation != null ? "ADB · Running" : "ADB terminal";
        if (serial && _serialShell is { Synchronized: false }) _terminalStatus.Text = "Serial · Shell response unconfirmed — return to the prompt and reconnect";
        else if (serial && SerialLogRunning) _terminalStatus.Text = "Serial · Logcat running (Ctrl+C or Stop Log to stop)";
        else if (serial && _operationCts != null) _terminalStatus.Text = "Serial · Running device operation…";
    }
    private void DetachTerminal()
    {
        if (_terminalWindow != null) { _terminalWindow.Activate(); return; }
        var window = new Form { Text = "ADB Connect | Terminal", MinimumSize = new(640, 420), Size = new(1000, 680), StartPosition = FormStartPosition.CenterScreen, Icon = Icon };
        try
        {
            var saved = JsonSerializer.Deserialize<int[]>(File.ReadAllText(TerminalBoundsFile));
            if (saved is { Length: 5 })
            {
                var rect = new Rectangle(saved[0], saved[1], Math.Clamp(saved[2], 640, 5000), Math.Clamp(saved[3], 420, 4000));
                if (Screen.AllScreens.Any(s => Rectangle.Intersect(s.WorkingArea, rect).Width >= 100 && Rectangle.Intersect(s.WorkingArea, rect).Height >= 100)) { window.StartPosition = FormStartPosition.Manual; window.Bounds = rect; }
                if (saved[4] == 1) window.WindowState = FormWindowState.Maximized;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        // Attach the empty form once; controls already have their theme hooks from the main form.
        AppTheme.Attach(window, () => _serialOutput.RefreshTheme());
        _terminalWindow = window; _terminalPage.Controls.Remove(_terminalWorkspace); window.Controls.Add(_terminalWorkspace);
        var returnButton = new Button { Text = "Terminal is open in another window — Bring back", Dock = DockStyle.Top, Height = 36 };
        returnButton.Click += (_, _) => DockTerminal(); _terminalPage.Controls.Add(returnButton);
        _terminalDetach.Text = "↙"; _terminalDetach.AccessibleName = "Return terminal to main window";
        window.FormClosing += (_, e) => { e.Cancel = true; if (!_closing) DockTerminal(); };
        window.Show();
        AppTheme.Apply(_terminalPage);
    }
    private void DockTerminal()
    {
        var window = _terminalWindow; if (window == null) return;
        SaveTerminalBounds(window); window.Controls.Remove(_terminalWorkspace);
        foreach (Control control in _terminalPage.Controls.Cast<Control>().ToArray()) control.Dispose();
        _terminalPage.Controls.Add(_terminalWorkspace); _terminalWindow = null;
        _terminalDetach.Text = "↗"; _terminalDetach.AccessibleName = "Open terminal in separate window";
        window.Dispose(); AppTheme.Apply(_terminalWorkspace); _serialOutput.RefreshTheme();
    }
    private static void SaveTerminalBounds(Form window)
    {
        var r = window.WindowState == FormWindowState.Normal ? window.Bounds : window.RestoreBounds;
        try { Directory.CreateDirectory(Path.GetDirectoryName(TerminalBoundsFile)!); File.WriteAllText(TerminalBoundsFile, JsonSerializer.Serialize(new[] { r.X, r.Y, r.Width, r.Height, window.WindowState == FormWindowState.Maximized ? 1 : 0 })); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}


