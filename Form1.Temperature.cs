namespace ADB_Connect;
public partial class Form1
{
    private CpuTemperatureReader _temperatureReader = null!;
    private CancellationTokenSource? _temperatureCancellation;
    private string? _temperatureSerial;
    private CpuReading? _cpuReading;
    private CpuCounters? _previousCpu;
    private bool _temperatureBusy;
    private Task _temperatureTask = Task.CompletedTask;
    private DateTime _lastResourceSample;
    private readonly UsageGauge _cpuGauge = new() { Caption = "CPU Usage", Visible = false };
    private readonly UsageGauge _ramGauge = new() { Caption = "RAM Usage", Visible = false };
    private void InitializeTemperature()
    {
        _temperatureReader = new(async (identity, command, token) =>
        {
            if (_closing || _operationCts != null || _serialPendingInput || SerialLogRunning) return (-1, "", "");
            if (SerialMode)
            {
                if (_serialShell is not { HasConfirmedShell: true, Synchronized: true } shell || _serialSession is not { IsRunning: true }) return (-1, "", "");
                var r = await shell.RunAsync(command, 15000, token); return (r.Code, r.Output, "");
            }
            var result = await AdbRunner.RunArgumentsAsync(new[] { "-s", _connectedSerial!, "shell", command }, 3000, token);
            return result;
        });
        _cpuGauge.SetBounds(274, 5, 118, 62); _ramGauge.SetBounds(398, 5, 118, 62);
        var header = _connectionBadge!.Parent!; header.Controls.Add(_cpuGauge); header.Controls.Add(_ramGauge);
        _connectionBadge.SetBounds(14, 36, 246, 34); _connectionBadge.AutoEllipsis = true;
        async void Refresh(object? sender, EventArgs e)
        {
            await RunUiOperationAsync(async () =>
            {
                if (!EnsureConnected()) return;
                var run = CaptureDeviceCommand();
                var result = await run(ResourceUsage.Command, 15000, OperationToken);
                ApplyResources(result.Code == 0 ? result.Output : "");
                // An explicit successful sample confirms the serial Shell for future idle sampling.
            });
        }
        _cpuGauge.Click += Refresh; _ramGauge.Click += Refresh;
        var timer = new System.Windows.Forms.Timer(components!) { Interval = 1000 };
        timer.Tick += async (_, _) => await SampleTemperatureAsync();
        Shown += async (_, _) => { timer.Start(); await SampleTemperatureAsync(); };
        Disposed += (_, _) => { _temperatureCancellation?.Cancel(); _temperatureCancellation?.Dispose(); };
    }
    private void SyncTemperatureDevice()
    {
        string? selected = _isConnected && !_closing ? (SerialMode ? "serial:" : "adb:") + _connectedSerial : null;
        if (selected == _temperatureSerial) return;
        _temperatureCancellation?.Cancel(); _temperatureCancellation?.Dispose();
        _temperatureCancellation = new(); _temperatureSerial = selected; _cpuReading = null; _previousCpu = null;
        _cpuGauge.Value = _ramGauge.Value = null;
        // A new connection can have different firmware even when COM/IP is reused.
        _temperatureReader?.Reset(selected);
    }
    private Task SampleTemperatureAsync()
    {
        SyncTemperatureDevice();
        if (DateTime.UtcNow - _lastResourceSample > TimeSpan.FromSeconds(15))
        { _cpuGauge.Value = _ramGauge.Value = null; _cpuReading = null; _previousCpu = null; UpdateConnectionBadge(_operationCts != null); }
        if (_temperatureBusy || _temperatureSerial == null || _closing || _operationCts != null || _terminalCancellation != null || _serialPendingInput || SerialLogRunning) return Task.CompletedTask;
        if (SerialMode && (_serialShell is not { HasConfirmedShell: true, Synchronized: true, Busy: false } || _serialSession is not { HasPendingSend: false } || tabControl1.SelectedTab == _terminalPage || _terminalWindow != null)) return Task.CompletedTask;
        _temperatureTask = SampleCoreAsync(); return _temperatureTask;
    }
    private async Task SampleCoreAsync()
    {
        _temperatureBusy = true; string identity = _temperatureSerial!; var token = _temperatureCancellation!.Token;
        try
        {
            var run = CaptureDeviceCommand();
            var resources = await run(ResourceUsage.Command, 15000, token);
            if (identity != _temperatureSerial || _closing || token.IsCancellationRequested) return;
            ApplyResources(resources.Code == 0 ? resources.Output : "");
            if (_operationCts == null)
            {
                var reading = await _temperatureReader.ReadAsync(identity, token);
                if (identity == _temperatureSerial && !token.IsCancellationRequested) _cpuReading = reading;
            }
        }
        catch (OperationCanceledException) { }
        catch { if (identity == _temperatureSerial) { _cpuReading = null; _cpuGauge.Value = _ramGauge.Value = null; } }
        finally
        {
            _temperatureBusy = false;
            if (!_closing && !IsDisposed) { UpdateConnectionBadge(_operationCts != null); UpdateTerminalControls(); }
        }
    }
    private void ApplyResources(string output)
    {
        _lastResourceSample = DateTime.UtcNow;
        var counters = ResourceUsage.Cpu(output); _cpuGauge.Value = ResourceUsage.CpuPercent(_previousCpu, counters);
        _previousCpu = counters; _ramGauge.Value = ResourceUsage.RamPercent(output);
    }
}
