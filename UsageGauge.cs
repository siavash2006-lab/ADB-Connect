using System.Drawing.Drawing2D;
namespace ADB_Connect;
internal sealed class UsageGauge : Control
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal string Caption { get; set; } = "CPU Usage";
    private double? _value;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal double? Value
    {
        get => _value;
        set
        {
            if (IsDisposed || Disposing) return;
            // A previously hidden gauge may create its HWND when it first appears.
            // Always do that on its parent's UI thread, including async samples.
            if (InvokeRequired) { Invoke((Action)(() => Value = value)); return; }
            _value = value is { } v && double.IsFinite(v) && v >= 0 && v <= 100 ? v : null;
            Visible = _value.HasValue;
            AccessibleDescription = Caption + ": " + (_value is { } n ? n.ToString("0.0") + "%" : "unavailable");
            Invalidate();
        }
    }
    internal UsageGauge() { DoubleBuffered = true; Size = new(118, 62); Visible = false; Cursor = Cursors.Hand; TabStop = true; AccessibleRole = AccessibleRole.Indicator; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.Clear(AppTheme.Surface);
        if (_value == null) return;
        int captionHeight = Font.Height + 2;
        float cx = Width / 2f, cy = Height - 18, radius = Math.Max(1, Math.Min(Width / 2f - 12, cy - captionHeight - 5));
        var arc = new RectangleF(cx - radius, cy - radius, radius * 2, radius * 2);
        using var green = new Pen(Color.LimeGreen, 2); using var amber = new Pen(Color.Goldenrod, 2); using var red = new Pen(Color.OrangeRed, 2);
        e.Graphics.DrawArc(green, arc, 180, 120); e.Graphics.DrawArc(amber, arc, 300, 36); e.Graphics.DrawArc(red, arc, 336, 24);
        if (_value is { } value)
        {
            double angle = Math.PI + Math.PI * value / 100;
            using var needle = new Pen(AppTheme.Text, 2); e.Graphics.DrawLine(needle, cx, cy, cx + (float)Math.Cos(angle) * (radius - 4), cy + (float)Math.Sin(angle) * (radius - 4));
        }
        using var dot = new SolidBrush(AppTheme.Text); e.Graphics.FillEllipse(dot, cx - 2, cy - 2, 4, 4);
        TextRenderer.DrawText(e.Graphics, Caption, Font, new Rectangle(0, 0, Width, captionHeight), AppTheme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(e.Graphics, _value is { } n ? n.ToString("0") + "%" : "—", Font, new Rectangle(0, Height - 16, Width, 16), _value >= 90 ? Color.OrangeRed : AppTheme.Dark ? Color.LimeGreen : Color.DarkGreen, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
}
