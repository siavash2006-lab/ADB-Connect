namespace ADB_Connect;
public partial class Form1
{
    private readonly SoftComboBox _connectionMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly Panel _networkConnection = new();
    private readonly Panel _serialConnection = new();
    private SerialShell? _serialShell;
    private SerialDevice? _serialDevice;
    private bool _serialPendingInput;
    private bool _operationViaSerial;
    private readonly Label _appOperationStatus = new() { Bounds = new(8, 303, 570, 40), AutoEllipsis = true };
    private bool SerialLogRunning => _serialLogTask is { IsCompleted: false };
    private void InitializeGlobalConnection()
    {
        _connectionMode.Items.AddRange(new object[] { "Network (ADB)", "Serial (COM)" });
        tabPage2.Controls.Add(_appOperationStatus);
        _connectionMode.SetBounds(0, 0, 180, 28); panel4.Controls.Add(_connectionMode);
        _networkConnection.SetBounds(0, 34, 596, 30);
        foreach (Control c in new Control[] { label1, txtIp, btnConnect, btnDisconnect, btnCheckDevice }) _networkConnection.Controls.Add(c);
        _serialConnection.SetBounds(0, 34, 596, 68);
        _terminalWorkspace.Controls.Remove(_serialBar); _terminalWorkspace.Controls.Remove(_serialProfilesBar);
        _serialConnection.Controls.Add(_serialProfilesBar); _serialConnection.Controls.Add(_serialBar);
        panel4.Controls.Add(_networkConnection); panel4.Controls.Add(_serialConnection);
        _connectionMode.SelectedIndexChanged += (_, _) =>
        {
            _selectedApps.Clear(); _appVersions.Clear(); _allPackagesList.Clear(); ApplyFilter(); _appOperationStatus.Text = ""; _hasPropertyResult = false; _propertyValue.Clear();
            _propertyHeading.Text = "Select a property to view its value here.";
            _connectedSerial = null; _isConnected = false;
            _terminalMode.Items.Clear();
            _terminalMode.Items.AddRange(SerialMode ? new object[] { "Shell" } : new object[] { "Shell", "ADB" });
            _terminalMode.SelectedIndex = 0;
            LayoutConnection(); UpdateUiByConnectionState();
        };
        _connectionMode.SelectedIndex = 0;
    }
    private void LayoutConnection()
    {
        int delta = SerialMode ? 72 : 34;
        _networkConnection.Visible = !SerialMode; _serialConnection.Visible = SerialMode;
        _serialBar.Visible = _serialProfilesBar.Visible = SerialMode;
        panel1.Top = 40 + delta; panelDeviceSelector.Top = 110 + delta;
        int contentDelta = delta - (SerialMode ? 38 : 0);
        tabControl1.Top = 158 + contentDelta; label6.Top = linkSpadra.Top = 566 + contentDelta;
        btnCancelOperation.Top = 557 + contentDelta; panel4.Height = 592 + contentDelta;
        ClientSize = new(620, 690 + contentDelta);
        panelDeviceSelector.Visible = !SerialMode;
    }
    private void UpdateConnectionControls(bool busy)
    {
        _connectionMode.Enabled = !busy && !_isConnected && !SerialActive && _terminalCancellation == null && !SerialLogRunning && _logSession is not { IsRunning: true } && !_scrcpyRunner.IsRunning && _scrcpyHostForm is not { IsDisposed: false };
        if (SerialMode)
        {
            button1.Enabled = comboBox2.Enabled = checkBox1.Enabled = false;
            btnBugreport.Enabled = false;
            label11.Text = "Live video and ZIP bugreport require a network ADB connection.";
            btnStartLog.Enabled = _isConnected && !busy && !SerialLogRunning;
            btnStopLog.Enabled = SerialLogRunning && !_closing;
            checkedListBox1.Enabled = !busy && !SerialLogRunning;
            if (SerialLogRunning)
                foreach (var b in AllControls(panel4).OfType<Button>())
                    if (b != btnStopLog && b != btnExportLog && b != btnClearLog && b != _serialConnect) b.Enabled = false;
        }
    }
    private SerialDevice RequireSerialDevice()
    {
        if (SerialLogRunning) throw new InvalidOperationException("Stop serial Logcat before running another device action.");
        if (_serialPendingInput || _serialSession is { HasPendingSend: true }) throw new InvalidOperationException("Finish the text in Terminal with Enter, or cancel it with Ctrl+C, and wait for the Android Shell prompt before using device actions.");
        return _serialDevice ?? throw new IOException("Connect the serial port and return to an Android Shell prompt first.");
    }
    private async Task<(int exitCode, string stdout, string stderr)> RunSerialDeviceAsync(string[] args, int timeout)
    {
        var device = RequireSerialDevice(); ShellResult result;
        if (args[0] == "reboot") result = await device.Reboot(args.Length > 1 ? args[1] : "", OperationToken);
        else
        {
            if (args[0] == "shell") args = args.Skip(1).ToArray();
            string command = string.Join(" ", args.Select(SerialShell.Quote));
            if (args[0] == "pm" && args.Length > 2 && args[1] == "list") result = await device.Packages(new[] { "shell" }.Concat(args).ToArray(), OperationToken);
            else if (args[0] == "pidof") result = await device.TryMethods(new[] { command, "/system/bin/" + command, "toybox " + command }, OperationToken);
            else if (args[0] == "logcat") result = await device.TryMethods(new[] { command, "/system/bin/" + command }, OperationToken);
            else result = await device.Run(command, OperationToken, timeout);
        }
        return (result.Code, result.Output, result.Ok ? "" : result.Output);
    }
    private async Task InstallSerialApkAsync(string path)
    {
        _canCancelOperation = true; UpdateUiByConnectionState();
        try
        {
            _appOperationStatus.Text = "Checking serial transfer methods and estimating time…";
            var installer = new SerialApkInstaller(RequireSerialDevice());
            string lastStatus = "";
            bool installed = await installer.Install(path, _serialSettings, (size, estimate) =>
            {
                string duration = estimate.TotalHours >= 1 ? $"{estimate.TotalHours:0.0} hours" : $"{estimate.TotalMinutes:0.0} minutes";
                return Task.FromResult(AppDialog.Show(this,
                    $"APK size: {size / 1048576.0:0.00} MiB\nSerial: {_serialSettings.Baud} baud\nEstimated transfer time: about {duration} (may take longer with flow control or device delays). Installation time is additional.\n\nTransfer, verify SHA-256 and install? The temporary APK on the device will be removed afterwards.",
                    "Confirm serial installation", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes);
            }, percent => { _appOperationStatus.Text = $"APK transfer: {percent}%"; AppendLog($"Serial APK transfer: {percent}%", Color.DodgerBlue); },
            message => { lastStatus = message; _appOperationStatus.Text = message; AppendLog(message, Color.Orange); }, OperationToken);
            if (installed)
            {
                try { await packageListUpdate(); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lastStatus += "\nAPK installed, but the application list could not be refreshed: " + ex.Message;
                    AppendLog(lastStatus, Color.Orange);
                }
                _appOperationStatus.Text = lastStatus;
                AppDialog.Show(this, "APK installed successfully." + Environment.NewLine + lastStatus, "Install APK", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else { _appOperationStatus.Text = "Installation cancelled before transfer."; AppendLog(_appOperationStatus.Text, Color.Orange); }
        }
        catch (OperationCanceledException) { _appOperationStatus.Text = "Installation cancelled. Check Device Logs for temporary-file cleanup status."; throw; }
        catch (Exception ex) { _appOperationStatus.Text = "Installation failed: " + ex.Message; throw; }
        finally { _canCancelOperation = false; UpdateUiByConnectionState(); }
    }
}

