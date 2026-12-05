using System.Runtime.InteropServices;
namespace ADB_Connect;

internal sealed class SerialConsole : RichTextBox
{
    internal readonly AnsiScreen Screen = new();
    internal event Action<string>? InputSent;
    internal string EnterSequence = "\r";
    internal string BackspaceSequence = "\x7f";
    internal bool Connected, Paused;
    private bool _dirty = true;
    private static readonly Color[] Colors = { Color.Black, Color.Maroon, Color.Green, Color.Olive, Color.Navy, Color.Purple, Color.Teal, Color.Silver, Color.Gray, Color.Red, Color.LimeGreen, Color.Goldenrod, Color.DodgerBlue, Color.Magenta, Color.Turquoise, Color.White };
    internal SerialConsole()
    {
        ReadOnly = true; WordWrap = false; DetectUrls = false; BorderStyle = BorderStyle.None;
        Font = new("Consolas", 10); HideSelection = false;
        var menu = new ContextMenuStrip(); menu.Items.Add("Copy", null, (_, _) => Copy()); menu.Items.Add("Paste", null, (_, _) => PasteSerial()); ContextMenuStrip = menu;
        Disposed += (_, _) => menu.Dispose();
    }
    internal void Receive(string text) { Screen.Feed(text); _dirty = true; }
    internal void ClearScreen() { Screen.Clear(); _dirty = true; Render(); }
    internal void RefreshTheme() { BorderStyle = BorderStyle.None; _dirty = true; Render(); }
    internal string Transcript => Screen.PlainText;
    internal static string EchoText(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n").Replace('\b', '\x7f').Replace("\x7f", "\b \b");
    internal void Render()
    {
        if (!_dirty || Paused || !IsHandleCreated) return;
        _dirty = false;
        int selected = SelectionStart, length = SelectionLength;
        bool follow = length == 0 && selected >= TextLength - 1;
        SendMessage(Handle, 0x0400 + 221, IntPtr.Zero, out Point scroll);
        SendMessage(Handle, 0x000B, IntPtr.Zero, IntPtr.Zero);
        try
        {
            Text = Screen.PlainText;
            SelectAll(); SelectionColor = AppTheme.Text; SelectionBackColor = BackColor;
            int offset = 0;
            foreach (var line in Screen.Lines)
            {
                for (int i = 0; i < line.Count;)
                {
                    var cell = line[i]; int end = i + 1;
                    while (end < line.Count && line[end].Foreground == cell.Foreground && line[end].Background == cell.Background) end++;
                    if (cell.Foreground >= 0 || cell.Background >= 0)
                    {
                        Select(offset + i, end - i);
                        SelectionColor = cell.Foreground < 0 ? AppTheme.Text : Colors[cell.Foreground];
                        SelectionBackColor = cell.Background < 0 ? BackColor : Colors[cell.Background];
                    }
                    i = end;
                }
                offset += line.Count + 1;
            }
            if (follow) { Select(TextLength, 0); ScrollToCaret(); }
            else { Select(Math.Min(selected, TextLength), Math.Min(length, Math.Max(0, TextLength - selected))); SendPoint(Handle, 0x0400 + 222, IntPtr.Zero, ref scroll); }
        }
        finally { SendMessage(Handle, 0x000B, (IntPtr)1, IntPtr.Zero); Invalidate(); }
    }
    private void PasteSerial()
    {
        if (!Connected) return;
        try
        {
            string value = Clipboard.GetText();
            if (value.Length > 8192) { AppDialog.Show(FindForm()!, "Paste is limited to 8192 characters.", "Serial paste"); return; }
            if (value.Contains('\r') || value.Contains('\n'))
                if (AppDialog.Show(FindForm()!, "This paste contains multiple lines and may execute commands immediately. Send it?", "Serial paste", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            InputSent?.Invoke(value.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", EnterSequence));
        }
        catch (ExternalException) { }
    }
    protected override void OnKeyPress(KeyPressEventArgs e) { e.Handled = true; if (Connected && !char.IsControl(e.KeyChar)) InputSent?.Invoke(e.KeyChar.ToString()); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.C && SelectionLength > 0) { Copy(); e.SuppressKeyPress = true; return; }
        if ((e.Control && e.KeyCode == Keys.V) || (e.Shift && e.KeyCode == Keys.Insert)) { PasteSerial(); e.SuppressKeyPress = true; return; }
        string? value = e.KeyCode == Keys.Back ? BackspaceSequence : KeySequence(e.KeyCode, e.Control, EnterSequence);
        if (value != null) { if (Connected) InputSent?.Invoke(value); e.SuppressKeyPress = true; return; }
        base.OnKeyDown(e);
    }
    internal static string? KeySequence(Keys key, bool control, string enter) => control && key is >= Keys.A and <= Keys.Z
        ? ((char)(key - Keys.A + 1)).ToString() : key switch
        { Keys.Enter => enter, Keys.Back => "\x7f", Keys.Tab => "\t", Keys.Escape => "\x1b", Keys.Up => "\x1b[A", Keys.Down => "\x1b[B", Keys.Right => "\x1b[C", Keys.Left => "\x1b[D", Keys.Home => "\x1b[H", Keys.End => "\x1b[F", Keys.Delete => "\x1b[3~", _ => null };
    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) == Keys.Tab || base.IsInputKey(keyData);
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        var cell = TextRenderer.MeasureText("M", Font, Size.Empty, TextFormatFlags.NoPadding);
        Screen.Columns = Math.Clamp((ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8) / Math.Max(1, cell.Width), 20, 512);
        Screen.Rows = Math.Clamp(ClientSize.Height / Math.Max(1, cell.Height), 5, 200);
    }
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, out Point l);
    [DllImport("user32.dll", EntryPoint = "SendMessage")] private static extern IntPtr SendPoint(IntPtr h, int m, IntPtr w, ref Point l);
}
