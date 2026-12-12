using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using ADB_Connect;

internal static class SerialChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool ok, string description) { if (!ok) throw new Exception(description); Console.WriteLine("PASS: " + description); }
    private sealed class FakePort : ISerialConnection
    {
        internal readonly ConcurrentQueue<byte[]> Received = new(), Sent = new();
        internal bool Disposed, Fail;
        public void Open() { }
        public int Read(byte[] buffer)
        {
            if (Fail) throw new IOException("Cable removed");
            if (Received.TryDequeue(out var bytes)) { bytes.CopyTo(buffer, 0); return bytes.Length; }
            Thread.Sleep(5); throw new TimeoutException();
        }
        public void Write(byte[] buffer) => Sent.Enqueue(buffer);
        public void Dispose() => Disposed = true;
    }
    private static void Wait(Func<bool> done)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!done() && clock.ElapsedMilliseconds < 5000) { Application.DoEvents(); Thread.Sleep(5); }
        Check(done(), "serial operation completes within timeout");
    }
    internal static void Run()
    {
        var screen = new AnsiScreen();
        screen.Feed("boot 1%\rboot 2%\x1b[K\r\nlogin: ");
        Check(screen.PlainText == "boot 2%\nlogin: ", "CR overwrites progress and partial prompts remain visible");
        screen.Feed("\x1b[3"); screen.Feed("1mred\x1b[0m\bX");
        Check(screen.Lines[1][7].Foreground == 1 && screen.PlainText.EndsWith("reX"), "split ANSI sequences, color reset and backspace");
        screen.Feed("\x1b]52;c;untrusted clipboard\a"); Check(!screen.PlainText.Contains("clipboard"), "OSC data never executes host actions");
        screen.Feed("\x1b[2J\x1b[HOK"); Check(screen.PlainText == "OK", "ANSI clear screen and cursor home");
        screen.Feed(string.Concat(Enumerable.Repeat("\r\nline", 1100))); Check(screen.Lines.Count == 1000, "serial scrollback is bounded");
        Check(SerialConsole.KeySequence(Keys.C, true, "\r") == "\x03" && SerialConsole.KeySequence(Keys.Up, false, "\r") == "\x1b[A" && SerialConsole.KeySequence(Keys.Enter, false, "\r\n") == "\r\n", "Ctrl+C, arrows and configurable Enter are transmitted");
        var settings = new SerialSettings { Port = "COM99" };
        using (var hardwareFlow = new SerialConnection(settings with { Flow = System.IO.Ports.Handshake.RequestToSend })) { }
        Check(SerialConsole.EchoText("x\r\n") == "x\r\n" && SerialConsole.EchoText("\x7f") == "\b \b", "local echo preserves CRLF and erases Backspace");
        bool rejected = false; try { (settings with { Baud = 0 }).Validate(); } catch (ArgumentException) { rejected = true; }
        Check(rejected, "invalid serial parameters rejected before connection");
        string log = Path.Combine(Path.GetTempPath(), "serial-check-" + Guid.NewGuid().ToString("N") + ".log");
        var port = new FakePort();
        var session = new SerialSession(settings, log, () => port);
        try
        {
            session.Opened.GetAwaiter().GetResult();
            var utf = Encoding.UTF8.GetBytes("دمای CPU\r\n");
            port.Received.Enqueue(utf[..1]); port.Received.Enqueue(utf[1..]);
            var collected = new StringBuilder();
            Wait(() => { while (session.TryRead(out string s)) collected.Append(s); return collected.ToString().Contains("CPU"); });
            Check(collected.ToString() == "دمای CPU\r\n", "incremental UTF-8 decoder handles split bytes");
            session.Send(new byte[] { 3 }); Wait(() => !port.Sent.IsEmpty);
            Check(port.Sent.TryPeek(out var sent) && sent.SequenceEqual(new byte[] { 3 }), "serial input reaches transport unchanged");
            port.Sent.TryDequeue(out _);
            byte[] paste = Encoding.ASCII.GetBytes(new string('p', 8192));
            Check(session.Send(paste), "long paste fits bounded transmit queue");
            Wait(() => port.Sent.Sum(x => x.Length) == paste.Length);
            Check(port.Sent.All(x => x.Length <= 256) && port.Sent.SelectMany(x => x).SequenceEqual(paste), "paste is sent in ordered small chunks with receive opportunities");
            session.StopAsync().GetAwaiter().GetResult();
            Check(port.Disposed && File.ReadAllBytes(log).SequenceEqual(utf), "stop closes transport and raw RX log preserves exact bytes");
        }
        finally { session.StopAsync().GetAwaiter().GetResult(); File.Delete(log); }
        var removed = new FakePort(); var broken = new SerialSession(settings, null, () => removed);
        broken.Opened.GetAwaiter().GetResult(); removed.Fail = true; Wait(() => broken.Completion.IsCompleted);
        Check(broken.Error == "Cable removed" && removed.Disposed, "unplug reports error and releases transport");
        Check(!broken.Send(new byte[] { 1 }), "no input accepted after disconnect");
        var denied = new SerialSession(settings, null, () => throw new UnauthorizedAccessException());
        try { denied.Opened.GetAwaiter().GetResult(); throw new Exception("Access denial expected"); } catch (IOException) { }
        denied.Completion.GetAwaiter().GetResult(); Check(denied.Error!.Contains("SecureCRT"), "busy or denied COM port produces actionable message");
        string overflowLog = Path.Combine(Path.GetTempPath(), "serial-overflow-" + Guid.NewGuid().ToString("N") + ".log");
        var floodPort = new FakePort(); var flood = new SerialSession(settings, overflowLog, () => floodPort);
        try
        {
            flood.Opened.GetAwaiter().GetResult();
            for (int i = 0; i < 400; i++) floodPort.Received.Enqueue(Encoding.ASCII.GetBytes(new string('x', 1024)));
            Wait(() => floodPort.Received.IsEmpty); flood.StopAsync().GetAwaiter().GetResult();
            Check(flood.DroppedChunks > 0 && new FileInfo(overflowLog).Length == 409600, "bounded display overflow never truncates raw RX log");
        }
        finally { flood.StopAsync().GetAwaiter().GetResult(); File.Delete(overflowLog); }
        CheckLayoutAndDetach();
    }
    private static void CheckLayoutAndDetach()
    {
        using var form = new Form1();
        T Field<T>(string n) => (T)typeof(Form1).GetField(n, Flags)!.GetValue(form)!;
        void Call(string n) => typeof(Form1).GetMethod(n, Flags)!.Invoke(form, null);
        var global = Field<ComboBox>("_connectionMode"); global.SelectedIndex = 1;
        var mode = Field<ComboBox>("_terminalMode");
        using (var settingsWindow = new SerialSettingsDialog(new SerialSettings { Port = "COM99" }))
        {
            settingsWindow.Show(); Application.DoEvents();
            Check(settingsWindow.Controls[0].Controls.OfType<Button>().All(b => b.Bottom <= settingsWindow.Controls[0].ClientSize.Height), "serial settings buttons fit within dialog");
            settingsWindow.Hide();
        }
        Check(!mode.Enabled && mode.Items.Count == 1 && mode.Text == "Shell" && Field<Button>("_serialConnect").Enabled, "Global Serial uses only Shell without any ADB connection");
        var surface = Field<SerialConsole>("_serialOutput");
        surface.Receive("boot\r\n\x1b[32mSerial ready\x1b[0m\r\nlogin: ");
        string before = surface.Transcript;
        var fake = new FakePort(); var session = new SerialSession(new SerialSettings { Port = "COM99" }, null, () => fake);
        session.Opened.GetAwaiter().GetResult();
        typeof(Form1).GetField("_serialSession", Flags)!.SetValue(form, session);
        try
        {
            Call("DetachTerminal"); Application.DoEvents();
            var window = Field<Form>("_terminalWindow");
            window.Size = new(1100, 750); Application.DoEvents();
            Check(window.MaximizeBox && window.FormBorderStyle == FormBorderStyle.Sizable && surface.Width > 900 && surface.Height > 400, "detached terminal fills a resizable window");
            Check(session.IsRunning && surface.Transcript == before, "detach preserves the exact session and console");
            surface.Paused = true; surface.Receive("root# "); surface.Render();
            Check(surface.Transcript.EndsWith("root# "), "paused display continues processing incoming data");
            surface.Paused = false; surface.Render();
            string dir = Path.Combine(AppContext.BaseDirectory, "serial-ui"); Directory.CreateDirectory(dir);
            foreach (var theme in new[] { ThemeMode.Dark, ThemeMode.Light })
            {
                AppTheme.SetMode(theme, false); Application.DoEvents();
                using var image = new Bitmap(window.Width, window.Height); window.DrawToBitmap(image, new Rectangle(Point.Empty, window.Size)); image.Save(Path.Combine(dir, theme + ".png"));
            }
            window.Close(); Application.DoEvents();
            Check(Field<Form?>("_terminalWindow") == null && !surface.IsDisposed && session.IsRunning, "window Close docks the console without disconnecting");
            Check(Field<Panel>("_terminalWorkspace").Parent == Field<TabPage>("_terminalPage"), "only one console workspace returns to the original tab");
        }
        finally { session.StopAsync().GetAwaiter().GetResult(); typeof(Form1).GetField("_serialSession", Flags)!.SetValue(form, null); AppTheme.SetMode(ThemeMode.System, false); }
    }
}

