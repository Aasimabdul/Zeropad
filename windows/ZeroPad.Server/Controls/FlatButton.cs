using System.Drawing.Drawing2D;

namespace ZeroPad.Server.Controls;

internal enum ButtonKind { Primary, Secondary, Link }

/// <summary>A plain painted button. The stock Button cannot be themed without a border or a white flash.</summary>
internal sealed class FlatButton : Control
{
    private bool _hover;
    private bool _down;

    public ButtonKind Kind { get; set; } = ButtonKind.Secondary;

    public FlatButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick |
                 ControlStyles.SupportsTransparentBackColor, true);
        TabStop = true;
        AutoSize = true;
        Cursor = Cursors.Hand;
        Font = Theme.Semibold(9.5f);
        Margin = new Padding(0, 0, 8, 0);
    }

    private float DpiScale => DeviceDpi / 96f;

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
        var padX = Kind == ButtonKind.Link ? 2 : 18;
        var padY = Kind == ButtonKind.Link ? 4 : 9;
        return new Size(text.Width + (int)(2 * padX * DpiScale), text.Height + (int)(2 * padY * DpiScale));
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) { _down = true; Focus(); Invalidate(); }
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); Parent?.PerformLayout(this, nameof(Text)); }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) OnClick(EventArgs.Empty);
        base.OnKeyUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color fill, text;
        switch (Kind)
        {
            case ButtonKind.Primary:
                fill = !Enabled ? Theme.Raised : _down ? Theme.AccentPressed : _hover ? Theme.AccentHover : Theme.Accent;
                text = Enabled ? Theme.OnAccent : Theme.TextFaint;
                break;
            case ButtonKind.Link:
                fill = Color.Empty;
                text = !Enabled ? Theme.TextFaint : _hover || _down ? Theme.Accent : Theme.TextDim;
                break;
            default:
                fill = !Enabled ? Theme.Surface : _down ? Theme.Surface : _hover ? Theme.RaisedHover : Theme.Raised;
                text = Enabled ? Theme.Text : Theme.TextFaint;
                break;
        }

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        if (fill != Color.Empty)
        {
            using var path = RoundedRect(bounds, (int)(6 * DpiScale));
            using var brush = new SolidBrush(fill);
            g.FillPath(brush, path);
        }

        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g, Text, Font, bounds, text, flags);

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Theme.TextDim, 1) { DashStyle = DashStyle.Dot };
            var focus = Rectangle.Inflate(bounds, -(int)(3 * DpiScale), -(int)(3 * DpiScale));
            g.DrawRectangle(pen, focus);
        }
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        var d = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
