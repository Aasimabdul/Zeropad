namespace ZeroPad.Server.Controls;

/// <summary>The pairing PIN, set large in two groups of three. Click to copy.</summary>
internal sealed class PinBox : Control
{
    private string _pin = "";
    private bool _hover;

    public event EventHandler? CopyRequested;

    public string Pin
    {
        get => _pin;
        set { _pin = value ?? ""; Invalidate(); }
    }

    public PinBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.StandardClick, true);
        Cursor = Cursors.Hand;
        Font = Theme.Mono(30f, FontStyle.Bold);
        Height = 64;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { CopyRequested?.Invoke(this, e); base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Surface);

        var shown = _pin.Length == 6 ? _pin[..3] + "  " + _pin[3..] : "······";
        var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        var area = new Rectangle(0, 0, Width, Height - 6);
        TextRenderer.DrawText(g, shown, Font, area, _hover ? Theme.Accent : Theme.Text, flags);

        // A thin rule under the digits, the only decoration.
        using var pen = new Pen(_hover ? Theme.Accent : Theme.Line, Math.Max(1f, DeviceDpi / 96f));
        g.DrawLine(pen, 0, Height - 2, Width, Height - 2);
    }
}
