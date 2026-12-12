using System.Text;
using System.Text.RegularExpressions;
namespace ADB_Connect;

internal readonly record struct ShellResult(int Code, string Output)
{
    internal bool Ok => Code == 0 && !Regex.IsMatch(Output, @"(^|\n)\s*(error\b|failure\b|exception\b)|permission denied|not found|securityexception|unknown (command|option)", RegexOptions.IgnoreCase);
}

// A completion marker contains control bytes which the echoed command cannot impersonate.
internal sealed class SerialShell : IDisposable
{
    private readonly SerialSession _session;
    private readonly SerialSettings _settings;
    private readonly SemaphoreSlim _gate = new(1);
    private readonly object _sync = new();
    private readonly StringBuilder _buffer = new();
    private TaskCompletionSource<ShellResult>? _reply;
    private TaskCompletionSource? _begun;
    private Action<string>? _stream;
    private string _begin = "", _end = "";
    private bool _started, _disposed;
    internal bool Busy { get; private set; }
    internal bool Synchronized { get; private set; } = true;
    internal bool HasConfirmedShell { get; private set; }
    internal void ManualInput() => HasConfirmedShell = false;
    internal SerialShell(SerialSession session, SerialSettings settings) { _session = session; _settings = settings; session.Received += Receive; }
    internal static string Quote(string s) => "'" + s.Replace("'", "'\"'\"'") + "'";
    internal async Task<ShellResult> RunAsync(string command, int timeoutMs, CancellationToken token, Action<string>? stream = null)
    {
        await _gate.WaitAsync(token);
        bool sent = false;
        CancellationTokenSource? deadline = null;
        try
        {
            if (!Synchronized || _disposed || !_session.IsRunning) throw new IOException("Serial Shell is not synchronized. Disconnect/reconnect and return to the Android Shell prompt before retrying.");
            token.ThrowIfCancellationRequested();
            string id = Guid.NewGuid().ToString("N");
            var reply = new TaskCompletionSource<ShellResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var begun = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_sync)
            {
                _begin = "\x1e" + id + "B\x1f"; _end = "\x1e" + id + "E:";
                _buffer.Clear(); _reply = reply; _begun = begun; _stream = stream; _started = false; Busy = true;
                _session.SuppressDisplay = true;
            }
            string line = $"printf '\\036{id}B\\037'; ( {command} ); __ac_rc=$?; printf '\\036{id}E:%s\\037' \"$__ac_rc\"" + _settings.NewLine;
            byte[] request = _settings.TextEncoding.GetBytes(line);
            if (request.Length > 3000) throw new ArgumentException("Serial command exceeds the safe console line length. Use a shorter device path.");
            if (!_session.Send(request)) throw new IOException("Serial transmit queue is full or disconnected.");
            sent = true;
            deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            if (timeoutMs > 0) deadline.CancelAfter(timeoutMs);
            var stopped = stream == null ? Task.Delay(Timeout.Infinite, deadline.Token) : StreamDeadline(begun.Task, deadline.Token);
            Task completed = await Task.WhenAny(reply.Task, _session.Completion, stopped);
            if (completed == reply.Task) return await reply.Task;
            if (completed == _session.Completion) { Synchronized = false; throw new IOException(_session.Error ?? "Serial port disconnected before command completion."); }
            _session.Interrupt();
            // A normal foreground logcat can return the marker after Ctrl+C. Never run fallbacks
            // after an unconfirmed timeout: the previous foreground program might still own stdin.
            if (await Task.WhenAny(reply.Task, Task.Delay(2000)) != reply.Task) Synchronized = false;
            else _ = await reply.Task;
            if (token.IsCancellationRequested) throw new OperationCanceledException(token);
            throw new TimeoutException("No confirmed Shell response. The device may be at login, in a bootloader, busy, or not provide an Android Shell. Return to the prompt and reconnect before retrying.");
        }
        catch { if (sent && _session.Completion.IsCompleted) Synchronized = false; throw; }
        finally { deadline?.Cancel(); deadline?.Dispose(); lock (_sync) { Busy = false; _session.SuppressDisplay = false; _reply = null; _begun = null; _stream = null; _buffer.Clear(); } _gate.Release(); }
    }
    private static async Task StreamDeadline(Task begun, CancellationToken token)
    {
        if (await Task.WhenAny(begun, Task.Delay(15000, token)) != begun) return;
        await Task.Delay(Timeout.Infinite, token);
    }
    private void Receive(string text)
    {
        lock (_sync)
        {
            if (_reply == null || _reply.Task.IsCompleted) return;
            _buffer.Append(text);
            if (!_started)
            {
                int at = _buffer.ToString().IndexOf(_begin, StringComparison.Ordinal);
                if (at < 0) { if (_buffer.Length > 8192) _buffer.Remove(0, _buffer.Length - _begin.Length); return; }
                _buffer.Remove(0, at + _begin.Length); _started = true; _begun?.TrySetResult();
            }
            string data = _buffer.ToString(); int end = data.IndexOf(_end, StringComparison.Ordinal);
            if (end >= 0)
            {
                int terminator = data.IndexOf('\x1f', end + _end.Length);
                if (terminator >= 0 && int.TryParse(data[(end + _end.Length)..terminator], out int code))
                {
                    HasConfirmedShell = true;
                    string output = data[..end];
                    try { _stream?.Invoke(output); _reply.TrySetResult(new(code, output.Trim('\r', '\n'))); }
                    catch (Exception ex) { _reply.TrySetException(ex); Synchronized = false; }
                    return;
                }
            }
            if (_stream != null && _buffer.Length > _end.Length + 32)
            {
                int emit = Math.Max(0, (end >= 0 ? end : _buffer.Length - _end.Length - 32));
                try { _stream(data[..emit]); _buffer.Remove(0, emit); }
                catch (Exception ex) { _reply.TrySetException(ex); Synchronized = false; _session.Interrupt(); }
            }
            else if (_buffer.Length > 1_000_000) { _reply.TrySetException(new IOException("Serial response exceeded 1 MB. Use streaming log capture for large output.")); Synchronized = false; _session.Interrupt(); }
        }
    }
    public void Dispose() { _disposed = true; _session.Received -= Receive; }
}
