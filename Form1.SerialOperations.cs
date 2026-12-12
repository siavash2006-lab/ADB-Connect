using System.Text;
using System.Text.RegularExpressions;
namespace ADB_Connect;
public partial class Form1
{
    private CancellationTokenSource? _serialLogCancellation;
    private Task? _serialLogTask;
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _serialLogDisplay = new();
    private async Task<(int exitCode, string stdout, string stderr)> RunSerialPackageOperationAsync(string operation, string package)
    {
        try
        {
            var result = await RequireSerialDevice().PackageOperation(operation, package, OperationToken);
            return (result.Code, result.Output, result.Ok ? "" : result.Output);
        }
        catch (Exception ex) when (ex is InvalidOperationException) { return (1, "", ex.Message); }
    }
    private async Task StartSerialLogAsync()
    {
        if (SerialLogRunning) return;
        var device = RequireSerialDevice();
        string package = txtPackageFilter.Text.Trim();
        string pid = package.Length > 0 ? await GetPidByPackageNameAsync(package) : "";
        if (package.Length > 0 && pid.Length == 0) throw new InvalidOperationException("The requested package is not running or its PID cannot be read.");
        string? executable = null;
        foreach (string method in new[] { "command -v logcat", "test -x /system/bin/logcat && printf /system/bin/logcat" })
        {
            var probe = await device.Run(method, OperationToken);
            if (probe.Ok && !string.IsNullOrWhiteSpace(probe.Output)) { executable = method.StartsWith("command") ? "logcat" : "/system/bin/logcat"; break; }
        }
        if (executable == null) throw new InvalidOperationException("Logcat is not available from this serial Shell.");
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ADB Connect", "Logs");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"Serial_{_serialSettings.Port}_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.txt");
        _serialLogCancellation = new(); _lastLogFile = path; rtbLog.Clear();
        _serialLogTask = CaptureSerialLogAsync(executable + " -v threadtime", path, pid, _serialLogCancellation);
        AppendLog("Serial Logcat file: " + path, Color.Green); UpdateUiByConnectionState();
    }
    private async Task CaptureSerialLogAsync(string command, string path, string pid, CancellationTokenSource cancellation)
    {
        try
        {
            using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
            var partial = new StringBuilder();
            void Line(string text)
            {
                string clean = text.TrimEnd('\r');
                if (pid.Length > 0)
                {
                    var match = Regex.Match(clean, @"^\d\d-\d\d\s+\S+\s+(\d+)\s+\d+\s+[VDIWEFAS]\s");
                    var brief = Regex.Match(clean, @"^[VDIWEFAS]/.*\(\s*(\d+)\):");
                    if ((!match.Success || match.Groups[1].Value != pid) && (!brief.Success || brief.Groups[1].Value != pid)) return;
                }
                writer.WriteLine(clean); writer.Flush();
                _serialLogDisplay.Enqueue(clean);
                while (_serialLogDisplay.Count > 1000) _serialLogDisplay.TryDequeue(out _);
            }
            void Receive(string chunk)
            {
                partial.Append(chunk);
                while (true)
                {
                    string value = partial.ToString(); int at = value.IndexOf('\n');
                    if (at < 0) break;
                    Line(value[..at]); partial.Remove(0, at + 1);
                }
                if (partial.Length > 65536) { Line(partial.ToString()); partial.Clear(); }
            }
            ShellResult result = new(1, "No Logcat method completed.");
            foreach (string method in new[] { command, command.Replace("-v threadtime", "-v brief"), "/system/bin/logcat -v threadtime" }.Distinct())
            {
                result = await (_serialShell ?? throw new IOException("Serial disconnected.")).RunAsync(method, 0, cancellation.Token, Receive);
                if (partial.Length > 0) { Line(partial.ToString()); partial.Clear(); }
                if (result.Ok) break;
            }
            if (!result.Ok) throw new InvalidOperationException("Serial Logcat methods failed or were denied: " + result.Output);
            AppendLog("Serial Logcat completed.", Color.Orange);
        }
        catch (OperationCanceledException) { if (!_closing) AppendLog("Serial Logcat stopped. The saved file is finalized.", Color.Orange); }
        catch (Exception ex)
        {
            if (!_closing) { AppendLog(ex.Message, Color.Red); AppDialog.Show(this, ex.Message, "Serial Logcat"); }
        }
        finally
        {
            if (_serialLogCancellation == cancellation) _serialLogCancellation = null;
            cancellation.Dispose();
            if (!_closing && !IsDisposed && IsHandleCreated) BeginInvoke((Action)UpdateUiByConnectionState);
        }
    }
    private async Task StopSerialLogAsync()
    {
        _serialLogCancellation?.Cancel();
        if (_serialLogTask is { } task) await task;
        _serialLogTask = null;
    }
}
