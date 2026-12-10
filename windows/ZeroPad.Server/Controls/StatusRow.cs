using System.Drawing.Drawing2D;

namespace ZeroPad.Server.Controls;

internal enum RowState { Idle, Good, Caution, Bad }

/// <summary>One line of status: a dot, a fixed label, then what is going on.</summary>
internal sealed class StatusRow : Control
{
    private string _value = "";
    private RowState _state = RowState.Idle;

    public string Caption { get; set; } = "";

    public string Value
    {
        get => _value;
        set { if (_value != value) { _value = value; Invalidate(); } }
    }

    public RowState State
    {
        get => _state;
        set { if (_state != value) { _state = value; Invalidate(); } }
    }

    public StatusRow()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        Font = Theme.Body(9.5f);
        Height = 28;
        Dock = DockStyle.Top;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var scale = DeviceDpi / 96f;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var colour = _state switch
        {
            RowState.Good => Theme.Good,
            RowState.Caution => Theme.Caution,
            RowState.Bad => Theme.Bad,
            _ => Theme.TextFaint,
        };

        var dot = (int)(8 * scale);
        using (var brush = new SolidBrush(colour))
            g.FillEllipse(brush, 0, (Height - dot) / 2, dot, dot);

        var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        var captionLeft = (int)(20 * scale);
        var valueLeft = (int)(168 * scale);
        TextRenderer.DrawText(g, Caption, Font, new Rectangle(captionLeft, 0, valueLeft - captionLeft, Height), Theme.TextDim, flags);
        TextRenderer.DrawText(g, _value, Font, new Rectangle(valueLeft, 0, Math.Max(0, Width - valueLeft), Height), Theme.Text, flags);
    }
}
