using System.Collections.Concurrent;
using System.IO.Ports;
using System.Text;
using System.Text.Json;

namespace ADB_Connect;

internal sealed record SerialSettings
{
    public string Name { get; set; } = "Default";
    public string Port { get; set; } = "";
    public int Baud { get; set; } = 115200;
    public int DataBits { get; set; } = 8;
    public Parity Parity { get; set; }
    public StopBits StopBits { get; set; } = StopBits.One;
    public Handshake Flow { get; set; }
    public bool Dtr { get; set; }
    public bool Rts { get; set; }
    public bool LocalEcho { get; set; }
    public string Enter { get; set; } = "CR";
    public string Encoding { get; set; } = "UTF-8";
    public string Backspace { get; set; } = "DEL";
    internal string NewLine => Enter switch { "LF" => "\n", "CRLF" => "\r\n", _ => "\r" };
    internal Encoding TextEncoding => Encoding == "ASCII" ? System.Text.Encoding.ASCII : new UTF8Encoding(false);
    internal void Validate()
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(Port, "^COM[1-9][0-9]*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) throw new ArgumentException("Select a COM port.");
        if (Baud < 50 || Baud > 4000000 || DataBits < 5 || DataBits > 8 || !Enum.IsDefined(Parity) ||
            !Enum.IsDefined(StopBits) || StopBits == StopBits.None || !Enum.IsDefined(Flow) ||
            Enter is not ("CR" or "LF" or "CRLF") || Encoding is not ("UTF-8" or "ASCII") || Backspace is not ("DEL" or "BS")) throw new ArgumentException("Invalid serial settings.");
    }
}

internal static class SerialProfiles
{
    internal static string PathName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ADB Connect", "serial-profiles.json");
    internal static List<SerialSettings> Load()
    {
        try { return JsonSerializer.Deserialize<List<SerialSettings>>(File.ReadAllText(PathName)) ?? new(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }
    internal static void Save(List<SerialSettings> profiles)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        File.WriteAllText(PathName, JsonSerializer.Serialize(profiles, new JsonSerializerOptions { WriteIndented = true }));
    }
}

// Transport seam keeps cancellation, decoding and logging testable without a physical COM port.
internal interface ISerialConnection : IDisposable
{
    void Open();
    int Read(byte[] buffer);
    void Write(byte[] buffer);
}
internal sealed class SerialConnection : ISerialConnection
{
    private readonly SerialPort _port;
    internal SerialConnection(SerialSettings s)
    {
        _port = new(s.Port, s.Baud, s.Parity, s.DataBits, s.StopBits)
        { Handshake = s.Flow, DtrEnable = s.Dtr, ReadTimeout = 30, WriteTimeout = 500 };
        // Hardware flow control owns RTS; assigning RtsEnable in that mode is invalid.
        if (s.Flow is not (Handshake.RequestToSend or Handshake.RequestToSendXOnXOff)) _port.RtsEnable = s.Rts;
    }
    public void Open() => _port.Open();
    public int Read(byte[] buffer) => _port.Read(buffer, 0, buffer.Length);
    public void Write(byte[] buffer) => _port.Write(buffer, 0, buffer.Length);
    public void Dispose() => _port.Dispose();
}

internal sealed class SerialSession
{
    private readonly ConcurrentQueue<byte[]> _outgoing = new();
    private readonly ConcurrentQueue<string> _incoming = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task Completion { get; private set; } = Task.CompletedTask;
    internal string? Error { get; private set; }
    internal int DroppedChunks;
    internal bool IsRunning => !Completion.IsCompleted;
    internal Task Opened => _opened.Task;
    internal event Action<string>? Received;
    internal volatile bool SuppressDisplay;
    private volatile bool _writing;
    internal bool HasPendingSend => _writing || !_outgoing.IsEmpty;
    internal void Interrupt()
    {
        while (_outgoing.TryDequeue(out _)) { }
        Send(new byte[] { 3 });
    }
    internal SerialSession(SerialSettings settings, string? logPath = null, Func<ISerialConnection>? factory = null)
    {
        settings.Validate();
        Completion = Task.Run(() => Run(settings, logPath, factory ?? (() => new SerialConnection(settings))));
    }
    internal bool Send(byte[] bytes)
    {
        int chunks = (bytes.Length + 255) / 256;
        if (_stop.IsCancellationRequested || Completion.IsCompleted || bytes.Length > 16384 || _outgoing.Count + chunks > 128) return false;
        for (int i = 0; i < bytes.Length; i += 256) _outgoing.Enqueue(bytes.AsSpan(i, Math.Min(256, bytes.Length - i)).ToArray());
        return true;
    }
    internal bool TryRead(out string text) => _incoming.TryDequeue(out text!);
    private void Run(SerialSettings settings, string? logPath, Func<ISerialConnection> factory)
    {
        try
        {
            using var log = logPath == null ? null : new FileStream(logPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            using var port = factory();
            port.Open(); _opened.TrySetResult();
            var bytes = new byte[4096]; var chars = new char[8192]; var decoder = settings.TextEncoding.GetDecoder();
            while (!_stop.IsCancellationRequested)
            {
                if (_outgoing.TryDequeue(out var outgoing))
                { _writing = true; try { port.Write(outgoing); } finally { _writing = false; } }
                try
                {
                    int count = port.Read(bytes);
                    if (count == 0) continue;
                    log?.Write(bytes, 0, count); log?.Flush(); // Raw RX is independent of display/pause/history limits.
                    int length = decoder.GetChars(bytes, 0, count, chars, 0, false);
                    if (length > 0)
                    {
                        string text = new(chars, 0, length);
                        bool suppress = SuppressDisplay;
                        Received?.Invoke(text);
                        if (!suppress) _incoming.Enqueue(text);
                    }
                    while (_incoming.Count > 256 && _incoming.TryDequeue(out _)) Interlocked.Increment(ref DroppedChunks);
                }
                catch (TimeoutException) { }
            }
        }
        catch (Exception ex)
        {
            Error = ex is UnauthorizedAccessException ? "Port access denied. Disconnect it in SecureCRT or other serial software first." : ex.Message;
            _opened.TrySetException(new IOException(Error, ex));
        }
        finally { _opened.TrySetCanceled(); }
    }
    internal async Task StopAsync() { _stop.Cancel(); await Completion; }
}
