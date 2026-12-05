using System.Text;
namespace ADB_Connect;

// Small, bounded ANSI/VT100 subset for serial shells and boot logs; no host escape actions.
internal sealed class AnsiScreen
{
    internal readonly record struct Cell(char Character, int Foreground = -1, int Background = -1);
    internal readonly List<List<Cell>> Lines = new() { new() };
    internal int Columns = 100, Rows = 24;
    internal int Row, Column;
    private int _fg = -1, _bg = -1, _state, _savedRow, _savedCol;
    private bool _bold;
    private readonly StringBuilder _escape = new();
    internal void Clear() { Lines.Clear(); Lines.Add(new()); Row = Column = _state = 0; _fg = _bg = -1; _bold = false; _escape.Clear(); }
    internal string PlainText => string.Join("\n", Lines.Select(l => new string(l.Select(c => c.Character).ToArray())));
    private int Top => Math.Max(0, Lines.Count - Rows);
    private void Ensure()
    {
        Row = Math.Clamp(Row, 0, Lines.Count + Math.Max(1, Rows));
        while (Lines.Count <= Row) Lines.Add(new());
        while (Lines.Count > 1000) { Lines.RemoveAt(0); Row--; _savedRow = Math.Max(0, _savedRow - 1); }
    }
    internal void Feed(string input)
    {
        foreach (char ch in input)
        {
            if (_state == 3) { if (ch == '\a') _state = 0; else if (ch == '\x1b') _state = 4; continue; }
            if (_state == 4) { _state = ch == '\\' ? 0 : 3; continue; }
            if (_state == 1)
            {
                _state = 0;
                if (ch == '[') { _state = 2; _escape.Clear(); }
                else if (ch == ']') _state = 3;
                else if (ch == '7') { _savedRow = Row; _savedCol = Column; }
                else if (ch == '8') { Row = _savedRow; Column = _savedCol; Ensure(); }
                else if (ch == 'c') Clear();
                continue;
            }
            if (_state == 2)
            {
                if (ch >= '@' && ch <= '~') { Execute(ch, _escape.ToString()); _state = 0; }
                else if (_escape.Length < 128) _escape.Append(ch);
                else { _escape.Clear(); _state = 0; }
                continue;
            }
            switch (ch)
            {
                case '\x1b': _state = 1; break;
                case '\r': Column = 0; break;
                case '\n': Row++; Column = 0; Ensure(); break;
                case '\b': Column = Math.Max(0, Column - 1); break;
                case '\t': do { Put(' '); } while (Column % 8 != 0); break;
                default: if (!char.IsControl(ch)) Put(ch); break;
            }
        }
    }
    private void Put(char c)
    {
        int width = Math.Clamp(Columns, 20, 512);
        if (Column >= width) { Row++; Column = 0; }
        Ensure(); var line = Lines[Row];
        while (line.Count <= Column) line.Add(new(' '));
        line[Column++] = new(c, _fg is >= 0 and < 8 && _bold ? _fg + 8 : _fg, _bg);
    }
    private void Execute(char command, string args)
    {
        if (args.StartsWith('?')) return; // Private screen modes are intentionally unsupported.
        var p = args.Split(';').Select(x => int.TryParse(x, out int n) ? Math.Clamp(n, 0, 10000) : 0).ToArray();
        int At(int i, int fallback = 1) => i < p.Length && p[i] != 0 ? p[i] : fallback;
        Ensure();
        switch (command)
        {
            case 'A': Row = Math.Max(Top, Row - At(0)); break;
            case 'B': Row = Math.Min(Top + Rows - 1, Row + At(0)); Ensure(); break;
            case 'C': Column = Math.Min(Columns - 1, Column + At(0)); break;
            case 'D': Column = Math.Max(0, Column - At(0)); break;
            case 'G': Column = Math.Min(Columns - 1, At(0) - 1); break;
            case 'H': case 'f': Row = Top + Math.Min(Rows, At(0)) - 1; Column = Math.Min(Columns, At(1)) - 1; Ensure(); break;
            case 'K':
                if (p[0] == 2) Lines[Row].Clear();
                else if (p[0] == 0 && Column < Lines[Row].Count) Lines[Row].RemoveRange(Column, Lines[Row].Count - Column);
                else if (p[0] == 1) for (int i = 0; i <= Column && i < Lines[Row].Count; i++) Lines[Row][i] = new(' ');
                break;
            case 'J':
                if (p[0] is 2 or 3) { Lines.Clear(); Lines.Add(new()); Row = Column = 0; }
                else if (p[0] == 0) { if (Column < Lines[Row].Count) Lines[Row].RemoveRange(Column, Lines[Row].Count - Column); if (Row + 1 < Lines.Count) Lines.RemoveRange(Row + 1, Lines.Count - Row - 1); }
                break;
            case 's': _savedRow = Row; _savedCol = Column; break;
            case 'u': Row = _savedRow; Column = _savedCol; Ensure(); break;
            case 'm':
                for (int i = 0; i < p.Length; i++)
                {
                    int n = p[i];
                    if (n == 0) { _fg = _bg = -1; _bold = false; }
                    else if (n == 1) _bold = true; else if (n == 22) _bold = false;
                    else if (n == 39) _fg = -1; else if (n == 49) _bg = -1;
                    else if (n is >= 30 and <= 37) _fg = n - 30;
                    else if (n is >= 90 and <= 97) _fg = n - 90 + 8;
                    else if (n is >= 40 and <= 47) _bg = n - 40;
                    else if (n is >= 100 and <= 107) _bg = n - 100 + 8;
                    else if (n is 38 or 48) { if (i + 1 < p.Length) i += p[i + 1] == 2 ? Math.Min(4, p.Length - i - 1) : Math.Min(2, p.Length - i - 1); }
                }
                break;
        }
    }
}
