using ADB_Connect;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Reflection;

internal static class SerialAutomationChecks
{
    private sealed class NoStartupForm : Form1 { protected override void OnShown(EventArgs e) { } }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
    private static void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS: " + name); }
    private sealed class ConsolePort : ISerialConnection
    {
        private readonly StringBuilder _line = new();
        internal readonly ConcurrentQueue<byte[]> Incoming = new();
        internal readonly ConcurrentQueue<string> Commands = new();
        internal Func<string, ShellResult> Execute = _ => new(0, "OK");
        internal bool Hold, RespondToInterrupt = true;
        internal bool NativeShell;
        private string? _heldId;
        public void Open() { }
        private void Emit(string text) { byte[] bytes = Encoding.UTF8.GetBytes(text); for (int i = 0; i < bytes.Length; i += 37) Incoming.Enqueue(bytes.AsSpan(i, Math.Min(37, bytes.Length - i)).ToArray()); }
        public int Read(byte[] buffer) { if (Incoming.TryDequeue(out var bytes)) { bytes.CopyTo(buffer, 0); return bytes.Length; } Thread.Sleep(1); throw new TimeoutException(); }
        public void Write(byte[] buffer)
        {
            foreach (byte b in buffer)
            {
                if (b == 3) { if (_heldId != null && RespondToInterrupt) { Emit("\x1e" + _heldId + "E:130\x1f"); _heldId = null; } _line.Clear(); continue; }
                if (b is 10 or 13)
                {
                    string line = _line.ToString(); _line.Clear(); if (line.Length == 0) continue;
                    var match = Regex.Match(line, @"\\036([a-f0-9]{32})B\\037");
                    if (!match.Success) continue;
                    string id = match.Groups[1].Value;
                    int start = line.IndexOf("; ( ", StringComparison.Ordinal) + 4;
                    string command = line[start..line.LastIndexOf(" ); __ac_rc=", StringComparison.Ordinal)];
                    Commands.Enqueue(command);
                    if (NativeShell)
                    {
                        var info = new System.Diagnostics.ProcessStartInfo("C:/Program Files/Git/bin/bash.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                        info.ArgumentList.Add("-c"); info.ArgumentList.Add(line);
                        using var process = System.Diagnostics.Process.Start(info)!;
                        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
                        process.WaitForExit(); Emit(line + "\r\n" + output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult()); continue;
                    }
                    var result = Execute(command);
                    Emit(line + "\r\nboot chatter\r\n"); // Literal echoed printf must never be mistaken for a reply.
                    Emit("\x1e" + id + "B\x1f" + result.Output);
                    if (Hold) _heldId = id; else Emit("\x1e" + id + "E:" + result.Code + "\x1f");
                }
                else _line.Append((char)b);
            }
        }
        public void Dispose() { }
    }
    internal static void Run() { Task.Run(RunAsync).GetAwaiter().GetResult(); CheckRouting(); }
    private static async Task RunAsync()
    {
        var settings = new SerialSettings { Port = "COM99" };
        var port = new ConsolePort(); var session = new SerialSession(settings, null, () => port);
        await session.Opened;
        using var shell = new SerialShell(session, settings); var device = new SerialDevice(shell);
        try
        {
            if (File.Exists("C:/Program Files/Git/bin/bash.exe"))
            {
                port.NativeShell = true;
                var native = await shell.RunAsync("printf '%s' " + SerialShell.Quote("a'b; literal $ text") + "; false", 10000, default);
                Check(native.Code == 1 && native.Output == "a'b; literal $ text", "actual POSIX shell validates command quoting, control-byte markers and exit status");
                string folderPath = Path.Combine(Path.GetTempPath(), "device-folders-" + Guid.NewGuid().ToString("N")).Replace('\\', '/');
                string childPath = folderPath + "/child space", filePath = folderPath + "/plain.txt";
                string shellFolder = "/" + folderPath[..1].ToLowerInvariant() + folderPath[2..];
                Directory.CreateDirectory(folderPath);
                try
                {
                    var files = new DeviceFiles((command, timeout, token) => shell.RunAsync(command, timeout, token));
                    Check((await files.Directories(shellFolder, default)).Length == 0, "device browser accepts an empty readable directory");
                    Directory.CreateDirectory(childPath); File.WriteAllText(filePath, "data");
                    Check((await files.Directories(shellFolder, default)).SequenceEqual(new[] { shellFolder + "/child space" }), "device browser lists directories with spaces and excludes files");
                    bool fileRejected = false;
                    try { await files.Directories(shellFolder + "/plain.txt", default); } catch (IOException) { fileRejected = true; }
                    Check(fileRejected, "device browser rejects a readable file as a directory");
                }
                finally { if (File.Exists(filePath)) File.Delete(filePath); if (Directory.Exists(childPath)) Directory.Delete(childPath); Directory.Delete(folderPath); }
                port.NativeShell = false;
            }
            port.Execute = _ => new(7, "permission denied\r\n");
            var result = await shell.RunAsync("id", 3000, default);
            Check(result.Code == 7 && result.Output == "permission denied", "serial framing excludes echo/boot noise and captures exit status across fragments");
            var visible = new StringBuilder(); while (session.TryRead(out string visibleText)) visible.Append(visibleText);
            Check(!visible.ToString().Contains("__ac_rc"), "private automation framing is hidden from the interactive console");
            port.Execute = command => command == "getprop ro.product.model" ? new(0, "TV Model") : new(0, "");
            var property = await device.Property("getprop ro.product.vendor.model", default);
            Check(property.Output == "TV Model", "property aliases are tried after empty values");
            port.Execute = command => command.StartsWith("cmd package") ? new(0, "package:com.example.tv") : new(127, "pm: not found");
            var packages = await device.Packages(CommandRules.PackageListArguments(), default);
            Check(CommandRules.InstalledPackages(packages.Output).SequenceEqual(new[] { "com.example.tv" }), "package list falls back to cmd package with user 0 preserved");
            port.Execute = command => command.StartsWith("cmd package resolve") ? new(0, "com.example.tv/.Main") : command.StartsWith("am start") ? new(0, "Status: ok") : new(1, "unsupported");
            var launch = await device.PackageOperation("start", "com.example.tv", default);
            Check(CommandRules.Succeeded("start", launch.Code, launch.Output, ""), "serial app launch resolves a TV activity before starting it");
            port.Execute = _ => new(1, "Permission denied");
            bool failed = false; try { await device.Reboot("recovery", default); } catch (InvalidOperationException) { failed = true; }
            Check(failed, "denied reboot methods report failure instead of success");
            port.Execute = _ => new(0, new string('l', 200) + "\n"); port.Hold = true;
            using (var cancel = new CancellationTokenSource())
            {
                var output = new StringBuilder(); var stream = shell.RunAsync("logcat -v threadtime", 0, cancel.Token, s => output.Append(s));
                for (int n = 0; n < 1000 && output.Length == 0; n++) await Task.Delay(2);
                Check(output.Length > 0, "serial Logcat streams before command exit");
                cancel.Cancel(); try { await stream; } catch (OperationCanceledException) { }
                Check(shell.Synchronized && !shell.Busy, "stopping owned Logcat returns to confirmed Shell framing");
            }
            port.Hold = false;
            await CheckInstaller(device, port, settings);
            port.Hold = true; port.RespondToInterrupt = false;
            bool timeout = false; try { await shell.RunAsync("busy", 100, default); } catch (TimeoutException) { timeout = true; }
            int before = port.Commands.Count;
            try { await shell.RunAsync("must-not-send", 100, default); } catch (IOException) { }
            Check(timeout && !shell.Synchronized && port.Commands.Count == before, "unconfirmed timeout quarantines the serial Shell and prevents further commands");
        }
        finally { await session.StopAsync(); }
    }
    private static void CheckRouting()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        using var form = new NoStartupForm();
        T Field<T>(string name) => (T)typeof(Form1).GetField(name, flags)!.GetValue(form)!;
        void Set(string name, object? value) => typeof(Form1).GetField(name, flags)!.SetValue(form, value);
        object? Call(string name, params object[] args) => typeof(Form1).GetMethod(name, flags)!.Invoke(form, args);
        void Pump(Task task)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!task.IsCompleted && clock.ElapsedMilliseconds < 10000) { Application.DoEvents(); Thread.Sleep(2); }
            if (!task.IsCompleted) throw new Exception("UI route timed out"); task.GetAwaiter().GetResult();
        }
        var mode = Field<ComboBox>("_connectionMode"); mode.SelectedIndex = 1;
        var settings = new SerialSettings { Port = "COM99" }; var port = new ConsolePort();
        var session = new SerialSession(settings, null, () => port); session.Opened.GetAwaiter().GetResult();
        using var shell = new SerialShell(session, settings);
        Set("_serialSession", session); Set("_serialShell", shell); Set("_serialDevice", new SerialDevice(shell)); Set("_serialSettings", settings); Set("_isConnected", true); Set("_connectedSerial", "COM99");
        string path = Path.Combine(Path.GetTempPath(), "serial-log-ui-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            Call("UpdateUiByConnectionState");
            form.Show(); Application.DoEvents();
            Check(!Field<UsageGauge>("_cpuGauge").Visible && !Field<UsageGauge>("_ramGauge").Visible, "usage gauges stay hidden until numeric samples are available");
            var components = (System.ComponentModel.IContainer)typeof(Form1).GetField("components", flags)!.GetValue(form)!;
            Check(components.Components.OfType<System.Windows.Forms.Timer>().Any(t => t.Interval == 1000), "telemetry polling is scheduled every one second");
            Check(!mode.Enabled && Field<ComboBox>("_terminalMode").Items.Count == 1 && !Field<Button>("button1").Enabled && Field<Button>("btnPackageList").Enabled, "global Serial locks connection type, exposes Shell and enables app actions while disabling live video");
            port.Execute = command => command.Contains("dumpsys package") ? new(0, "Package [com.example.tv] (123):\n versionCode=23 minSdk=21\n versionName=2.3.4\n") : new(0, "package:com.example.tv");
            var list = (Task)Call("packageListUpdate")!; Pump(list);
            Check(Field<DataGridView>("checkedListBox1").Rows.Cast<DataGridViewRow>().Any(r => (string?)r.Tag == "com.example.tv"), "App Management list uses the global serial connection");
            var table = Field<DataGridView>("checkedListBox1"); var batch = Field<CheckBox>("_batchApps");
            Check((string?)table.Rows[0].Cells["Version"].Value == "2.3.4", "app inventory renders the queried version in its own column");
            Check(!table.Columns[0].Visible && table.Columns["Version"] != null && table.Columns["More"] is DataGridViewButtonColumn, "app rows show package, version and a menu without default checkboxes");
            Field<TabControl>("tabControl1").SelectedTab = Field<TabPage>("tabPage2"); Application.DoEvents();
            batch.Checked = true; table.CurrentCell = table.Rows[0].Cells[0]; table.Focus(); Application.DoEvents();
            var cell = table.GetCellDisplayRectangle(0, 0, true); int point = (cell.Top + cell.Height / 2) << 16 | (cell.Left + cell.Width / 2);
            SendMessage(table.Handle, 0x201, (IntPtr)1, (IntPtr)point); SendMessage(table.Handle, 0x202, IntPtr.Zero, (IntPtr)point); Application.DoEvents();
            Check(table.Rows[0].Cells[0].Value is true && Field<HashSet<string>>("_selectedApps").Contains("com.example.tv"), "one click selects a batch checkbox");
            batch.Checked = false;
            typeof(DataGridView).GetMethod("OnCellContentClick", flags)!.Invoke(table, new object[] { new DataGridViewCellEventArgs(3, 0) }); Application.DoEvents();
            var rowMenu = Field<ContextMenuStrip>("_appRowMenu");
            Check(new[] { "Run", "Uninstall", "Stop", "Get APK…" }.All(text => rowMenu.Items.Cast<ToolStripItem>().Any(item => item.Text == text)), "row menu exposes the requested app actions and APK export");
            Check(!rowMenu.ShowImageMargin && !rowMenu.ShowCheckMargin, "app context menu has no unused white image/check gutter"); rowMenu.Close();
            Field<TabControl>("tabControl1").SelectedTab = Field<TabPage>("tabPage1"); Application.DoEvents();
            port.Execute = _ => new(0, "14");
            Pump((Task)Call("ReadPropertyAsync", Field<Button>("btnVersion"), "shell getprop ro.build.version.release")!);
            Check(Field<TextBox>("_propertyValue").Text == "14", "property buttons use global serial and display the returned value");
            Field<Button>("_clearProperty").PerformClick(); Check(Field<TextBox>("_propertyValue").Text.Length == 0, "Clear removes the inline property result");
            int sample = 0;
            port.Execute = command => command.Contains("/proc/stat") ? new(0, sample++ == 0 ? "cpu 100 0 0 100 10 0 0 0\nMemTotal: 1000 kB\nMemAvailable: 250 kB\n" : "cpu 120 0 0 120 10 0 0 0\nMemTotal: 1000 kB\nMemAvailable: 250 kB\n") : new(0, "/sys/class/thermal/thermal_zone0/temp|cpu-thermal|57000");
            Pump((Task)Call("SampleTemperatureAsync")!); Pump((Task)Call("SampleTemperatureAsync")!);
            Check(Field<UsageGauge>("_cpuGauge").Value == 50 && Field<UsageGauge>("_ramGauge").Value == 75 && Field<CpuReading>("_cpuReading").Celsius == 57, "serial telemetry supplies CPU/RAM gauges and CPU temperature");
            Check(Field<UsageGauge>("_cpuGauge").Visible && Field<UsageGauge>("_ramGauge").Visible, "usage gauges appear only after valid numeric readings");
            string dir = Path.Combine(AppContext.BaseDirectory, "global-connection-ui"); Directory.CreateDirectory(dir);
            foreach (var theme in new[] { ThemeMode.Dark, ThemeMode.Light })
            {
                AppTheme.SetMode(theme, false); Application.DoEvents();
                Check(Field<UsageGauge>("_cpuGauge").Visible && Field<UsageGauge>("_cpuGauge").Value == 50 && Field<UsageGauge>("_ramGauge").Visible, "theme changes retain valid telemetry gauges: " + theme);
                Check(GetWindowThreadProcessId(Field<UsageGauge>("_cpuGauge").Handle, out _) == GetWindowThreadProcessId(form.Handle, out _), "numeric gauge handles belong to the UI thread");
                using var image = new Bitmap(form.Width, form.Height); form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size)); image.Save(Path.Combine(dir, "Serial-" + theme + ".png"));
                Check(Field<UsageGauge>("_cpuGauge").Value == 50 && Field<UsageGauge>("_cpuGauge").Visible, "rendering retains numeric gauge state: " + theme);
                using (var gaugeImage = new Bitmap(118, 62)) { Field<UsageGauge>("_cpuGauge").DrawToBitmap(gaugeImage, new Rectangle(0, 0, 118, 62)); gaugeImage.Save(Path.Combine(dir, "Gauge-" + theme + ".png")); }
                Field<TabControl>("tabControl1").SelectedTab = Field<TabPage>("tabPage2"); Application.DoEvents();
                using (var appImage = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(appImage, new Rectangle(Point.Empty, form.Size)); appImage.Save(Path.Combine(dir, "Apps-" + theme + ".png")); }
                batch.Checked = true;
                using (var batchImage = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(batchImage, new Rectangle(Point.Empty, form.Size)); batchImage.Save(Path.Combine(dir, "Batch-" + theme + ".png")); }
                batch.Checked = false; Field<TabControl>("tabControl1").SelectedTab = Field<TabPage>("tabPage1"); Application.DoEvents();
            }
            Call("ApplyResources", "Permission denied"); Call("UpdateConnectionBadge", false);
            Check(!Field<UsageGauge>("_cpuGauge").Visible && !Field<UsageGauge>("_ramGauge").Visible, "unavailable readings hide the complete gauges even after the connection badge refreshes");
            port.Execute = _ => new(0, "unfiltered log line\nkeyword log line\n" + new string('x', 120)); port.Hold = true;
            Field<TextBox>("txtFilter").Text = "keyword"; Field<RichTextBox>("rtbLog").Clear();
            var cancellation = new CancellationTokenSource(); Set("_serialLogCancellation", cancellation);
            var capture = (Task)Call("CaptureSerialLogAsync", "logcat -v threadtime", path, "", cancellation)!; Set("_serialLogTask", capture);
            var clock2 = System.Diagnostics.Stopwatch.StartNew();
            string ReadLive()
            {
                if (!File.Exists(path)) return "";
                using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                return reader.ReadToEnd();
            }
            while ((!ReadLive().Contains("keyword log line") || !Field<RichTextBox>("rtbLog").Text.Contains("keyword log line")) && clock2.ElapsedMilliseconds < 5000) { Application.DoEvents(); Call("FlushLogToRtb"); Thread.Sleep(2); }
            Check(Field<RichTextBox>("rtbLog").Text.Contains("keyword log line") && !Field<RichTextBox>("rtbLog").Text.Contains("unfiltered log line"), "serial Logcat display honors the keyword filter");
            Pump((Task)Call("StopLogAsync")!);
            string raw = File.ReadAllText(path);
            Check(raw.Contains("unfiltered log line") && raw.Contains("keyword log line") && !raw.Contains("__ac_rc"), "serial Logcat raw file is finalized and independent of display filters and command echo");
        }
        finally
        {
            Pump((Task)Call("StopLogAsync")!);
            session.StopAsync().GetAwaiter().GetResult(); Set("_serialSession", null); Set("_serialShell", null); Set("_serialDevice", null); Set("_isConnected", false); Set("_connectedSerial", null);
            if (File.Exists(path)) File.Delete(path);
            mode.SelectedIndex = 0;
            Check(Field<ComboBox>("_terminalMode").Items.Cast<string>().SequenceEqual(new[] { "Shell", "ADB" }), "network connection restores the two Terminal modes");
            AppTheme.SetMode(ThemeMode.System, false);
        }
    }
    private static async Task CheckInstaller(SerialDevice device, ConsolePort port, SerialSettings settings)
    {
        string path = Path.Combine(Path.GetTempPath(), "apk-check-" + Guid.NewGuid().ToString("N") + ".apk");
        byte[] data = Enumerable.Range(0, 1801).Select(x => (byte)(x % 251)).ToArray(); await File.WriteAllBytesAsync(path, data);
        var encoded = new StringBuilder(); byte[]? installed = null; bool cleaned = false, badHash = false;
        Action? onChunk = null;
        port.Execute = command =>
        {
            if (command == "test -w /data/local/tmp") return new(0, "");
            if (command.StartsWith("printf 'T0s=' |")) return new(0, "OK");
            if (command.StartsWith("printf '' |")) return new(0, Convert.ToHexString(SHA256.HashData(Array.Empty<byte>())).ToLowerInvariant() + "  -");
            if (command.Contains(">/dev/null")) return new(0, "");
            if (command.StartsWith("mkdir ") || command.StartsWith(": >")) return new(0, "");
            if (command.Contains(" >> ")) { encoded.Append(Regex.Match(command, @"printf '%s' '([^']*)'").Groups[1].Value); onChunk?.Invoke(); return new(0, ""); }
            if (command.StartsWith("base64 -d ")) return new(0, "");
            if (command.StartsWith("chmod 755 ")) return new(0, "");
            if (command.StartsWith("sha256sum ")) return new(0, (badHash ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(Convert.FromBase64String(encoded.ToString()))).ToLowerInvariant()) + "  payload.apk");
            if (command.StartsWith("pm install")) { installed = Convert.FromBase64String(encoded.ToString()); return new(0, "Success"); }
            if (command.StartsWith("rm -f ")) { cleaned = true; return new(0, ""); }
            return new(1, "unsupported");
        };
        try
        {
            var installer = new SerialApkInstaller(device); int progress = 0;
            bool declined = await installer.Install(path, settings, (_, _) => Task.FromResult(false), _ => { }, _ => { }, default);
            Check(!declined && installed == null && !cleaned && encoded.Length == 0 && !port.Commands.Any(c => c.StartsWith("mkdir")), "declining serial estimate creates no remote files and sends no APK payload");
            bool result = await installer.Install(path, settings, (size, estimate) => { Check(size == data.Length && estimate.TotalSeconds >= SerialApkInstaller.MinimumSeconds(size, settings), "APK estimate includes exact size, framing and measured latency"); return Task.FromResult(true); }, p => progress = p, _ => { }, default);
            Check(result && installed!.SequenceEqual(data) && progress == 100 && cleaned && File.ReadAllBytes(path).SequenceEqual(data), "confirmed APK transfer verifies SHA-256, installs exact bytes, cleans only remote staging and preserves PC file");
            encoded.Clear(); installed = null; cleaned = false; badHash = true;
            bool rejected = false; try { await installer.Install(path, settings, (_, _) => Task.FromResult(true), _ => { }, _ => { }, default); } catch (IOException) { rejected = true; }
            Check(rejected && installed == null && cleaned, "corrupted APK never installs and its owned staging files are cleaned");
            encoded.Clear(); installed = null; cleaned = false; badHash = false;
            using var cancellation = new CancellationTokenSource(); onChunk = cancellation.Cancel;
            bool cancelled = false;
            try { await installer.Install(path, settings, (_, _) => Task.FromResult(true), _ => { }, _ => { }, cancellation.Token); }
            catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled && installed == null && cleaned && encoded.Length > 0, "cancelling a partial APK transfer skips installation and cleans owned staging when the Shell confirms interruption");
        }
        finally { File.Delete(path); }
    }
}

