using System.IO.Ports;
namespace ADB_Connect;

internal sealed class SerialSettingsDialog : Form
{
    internal SerialSettings Result { get; private set; }
    internal SerialSettingsDialog(SerialSettings initial)
    {
        Result = initial with { };
        Text = "Serial settings / Save profile"; StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
        ClientSize = new(410, 445); AutoScaleMode = AutoScaleMode.Dpi;
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(16), ColumnCount = 2, RowCount = 11 };
        grid.ColumnStyles.Add(new(SizeType.Absolute, 145)); grid.ColumnStyles.Add(new(SizeType.Percent, 100));
        Controls.Add(grid);
        Control Row(string label, Control c)
        {
            grid.RowStyles.Add(new(SizeType.Absolute, 33));
            grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
            c.Dock = DockStyle.Fill; grid.Controls.Add(c); return c;
        }
        ComboBox Choice(string label, string[] items, string selected)
        {
            var c = new SoftComboBox { DropDownStyle = ComboBoxStyle.DropDownList }; c.Items.AddRange(items); c.SelectedItem = selected; Row(label, c); return c;
        }
        var name = (TextBox)Row("Profile name", new TextBox { Text = initial.Name, MaxLength = 60 });
        var bits = Choice("Data bits", new[] { "5", "6", "7", "8" }, initial.DataBits.ToString());
        var parity = Choice("Parity", Enum.GetNames<Parity>(), initial.Parity.ToString());
        var stop = Choice("Stop bits", new[] { "One", "OnePointFive", "Two" }, initial.StopBits.ToString());
        var flow = Choice("Flow control", Enum.GetNames<Handshake>(), initial.Flow.ToString());
        var enter = Choice("Enter sends", new[] { "CR", "LF", "CRLF" }, initial.Enter);
        var backspace = Choice("Backspace sends", new[] { "DEL", "BS" }, initial.Backspace);
        var encoding = Choice("Text encoding", new[] { "UTF-8", "ASCII" }, initial.Encoding);
        var dtr = (CheckBox)Row("DTR", new CheckBox { Text = "Enabled", Checked = initial.Dtr });
        var rts = (CheckBox)Row("RTS", new CheckBox { Text = "Enabled", Checked = initial.Rts });
        var echo = (CheckBox)Row("Local echo", new CheckBox { Text = "Show typed characters", Checked = initial.LocalEcho });
        flow.SelectedIndexChanged += (_, _) => { rts.Enabled = !flow.Text.Contains("RequestToSend"); };
        rts.Enabled = !flow.Text.Contains("RequestToSend");
        var save = new Button { Text = "Save", DialogResult = DialogResult.None, Dock = DockStyle.Fill };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Dock = DockStyle.Fill };
        grid.Controls.Add(cancel); grid.Controls.Add(save); AcceptButton = save; CancelButton = cancel;
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) { name.Focus(); return; }
            Result = initial with { Name = name.Text.Trim(), DataBits = int.Parse(bits.Text), Parity = Enum.Parse<Parity>(parity.Text), StopBits = Enum.Parse<StopBits>(stop.Text), Flow = Enum.Parse<Handshake>(flow.Text), Enter = enter.Text, Backspace = backspace.Text, Encoding = encoding.Text, Dtr = dtr.Checked, Rts = rts.Checked, LocalEcho = echo.Checked };
            DialogResult = DialogResult.OK;
        };
        AppTheme.Attach(this);
    }
}
