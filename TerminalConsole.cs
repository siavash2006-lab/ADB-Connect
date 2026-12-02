namespace ADB_Connect;

// Read-only history with a managed, editable prompt on the same console surface.
internal sealed class TerminalConsole : RichTextBox
{
    private int _inputStart = -1;
    private readonly List<string> _history = new();
    private int _historyIndex;
    internal string Prompt = "shell> ";
    internal event Action<string>? CommandSubmitted;
    internal event Action? CancelRequested;
    internal string Input => _inputStart < 0 ? "" : Text[_inputStart..];
    internal TerminalConsole()
    {
        ReadOnly = true; WordWrap = false; DetectUrls = false;
        Font = new Font("Consolas", 9);
        var menu = new ContextMenuStrip();
        menu.Items.Add("Copy", null, (_, _) => Copy());
        menu.Items.Add("Paste", null, (_, _) => PasteInput());
        ContextMenuStrip = menu;
        Disposed += (_, _) => menu.Dispose();
    }
    internal void BeginInput()
    {
        if (_inputStart >= 0) return;
        Select(TextLength, 0);
        if (TextLength > 0 && !Text.EndsWith("\n")) ReplaceSelection(Environment.NewLine);
        ReplaceSelection(Prompt); _inputStart = TextLength; _historyIndex = _history.Count;
        Select(TextLength, 0); ScrollToCaret();
    }
    internal void AppendOutput(string text)
    {
        string input = Input;
        bool active = _inputStart >= 0;
        if (active) { Select(_inputStart - Prompt.Length, TextLength - _inputStart + Prompt.Length); ReplaceSelection(""); _inputStart = -1; }
        LogViewWriter.Append(this, text, AppTheme.Text, 3000, 250000);
        if (active) { BeginInput(); Insert(input); }
    }
    internal void ChangePrompt(string prompt)
    {
        string input = Input;
        if (_inputStart >= 0) { Select(_inputStart - Prompt.Length, TextLength - _inputStart + Prompt.Length); ReplaceSelection(""); _inputStart = -1; }
        Prompt = prompt; BeginInput(); Insert(input);
    }
    internal void ClearConsole()
    {
        bool active = _inputStart >= 0; _inputStart = -1; Clear();
        if (active) BeginInput();
    }
    private void ReplaceSelection(string value)
    {
        ReadOnly=false;
        try { base.SelectedText=value; ClearUndo(); }
        finally { ReadOnly=true; }
    }
    private void Insert(string value)
    {
        if (_inputStart < 0) return;
        if (SelectionStart < _inputStart) Select(TextLength, 0);
        ReplaceSelection(value); ScrollToCaret();
    }
    private void PasteInput()
    {
        if (_inputStart < 0) return;
        try { Insert(Clipboard.GetText().Replace("\r", "").Replace("\n", " ")); }
        catch (System.Runtime.InteropServices.ExternalException) { }
    }
    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        e.Handled = true;
        if (!char.IsControl(e.KeyChar)) Insert(e.KeyChar.ToString());
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.C) { if (SelectionLength > 0) Copy(); else CancelRequested?.Invoke(); e.SuppressKeyPress = true; return; }
        if (e.Control && e.KeyCode == Keys.V || e.Shift && e.KeyCode == Keys.Insert) { PasteInput(); e.SuppressKeyPress = true; return; }
        if (e.Control && e.KeyCode is Keys.X or Keys.Z or Keys.Y) { e.SuppressKeyPress = true; return; }
        if (_inputStart >= 0 && e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            string command = Input; Select(TextLength, 0); ReplaceSelection(Environment.NewLine); _inputStart = -1;
            if (string.IsNullOrWhiteSpace(command)) { BeginInput(); return; }
            if (_history.Count == 0 || _history[^1] != command) _history.Add(command);
            if (_history.Count > 100) _history.RemoveAt(0);
            CommandSubmitted?.Invoke(command); return;
        }
        if (_inputStart >= 0 && e.KeyCode is Keys.Up or Keys.Down)
        {
            e.SuppressKeyPress = true;
            _historyIndex = Math.Clamp(_historyIndex + (e.KeyCode == Keys.Up ? -1 : 1), 0, _history.Count);
            Select(_inputStart, TextLength - _inputStart); ReplaceSelection(_historyIndex < _history.Count ? _history[_historyIndex] : ""); return;
        }
        if (_inputStart >= 0 && e.KeyCode is Keys.Back or Keys.Delete)
        {
            e.SuppressKeyPress = true;
            if (SelectionStart < _inputStart) return;
            if (SelectionLength > 0) ReplaceSelection("");
            else if (e.KeyCode == Keys.Back && SelectionStart > _inputStart) { Select(SelectionStart - 1, 1); ReplaceSelection(""); }
            else if (e.KeyCode == Keys.Delete && SelectionStart < TextLength) { Select(SelectionStart, 1); ReplaceSelection(""); }
            return;
        }
        if (_inputStart >= 0 && e.KeyCode == Keys.Home && !e.Control) { Select(_inputStart, 0); e.SuppressKeyPress = true; return; }
        if (_inputStart >= 0 && e.KeyCode == Keys.Left && SelectionStart <= _inputStart && !e.Shift) { e.SuppressKeyPress = true; return; }
        if (e.KeyCode is Keys.Enter or Keys.Back or Keys.Delete) { e.SuppressKeyPress = true; return; }
        base.OnKeyDown(e);
    }
}
