using System.Drawing.Drawing2D;

namespace TgWindowMirror.Controls;

public enum Md3ButtonStyle { Filled, Tonal, Text, Outlined }

public sealed class Md3Button : Button
{
    Md3ButtonStyle style = Md3ButtonStyle.Filled;
    bool hover;
    bool pressed;

    public Md3Button()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        Font = Theme.LabelLarge;
        AutoSize = true;
        Padding = new Padding(20, 10, 20, 10);
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
    }

    public Md3ButtonStyle Style
    {
        get => style;
        set { style = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        int radius = Math.Min(rect.Width, rect.Height) / 2;

        Color background = style switch
        {
            Md3ButtonStyle.Filled => Theme.Primary,
            Md3ButtonStyle.Tonal => Theme.SecondaryContainer,
            _ => Color.Transparent,
        };
        Color foreground = style switch
        {
            Md3ButtonStyle.Filled => Theme.OnPrimary,
            Md3ButtonStyle.Tonal => Theme.OnSecondaryContainer,
            _ => Theme.Primary,
        };
        if (!Enabled)
        {
            background = Color.FromArgb(31, Theme.OnSurface);
            foreground = Color.FromArgb(97, Theme.OnSurface);
        }

        using var path = Theme.RoundedRect(rect, radius);
        if (background.A > 0)
        {
            using var brush = new SolidBrush(background);
            g.FillPath(brush, path);
        }
        if (style == Md3ButtonStyle.Outlined)
        {
            using var pen = new Pen(Enabled ? Theme.Outline : Color.FromArgb(97, Theme.Outline));
            g.DrawPath(pen, path);
        }
        if (Enabled && (hover || pressed))
            Theme.FillStateLayer(g, foreground, path, pressed ? 0.10 : 0.08);
        if (Focused && ShowFocusCues)
        {
            var inner = Rectangle.Inflate(rect, -3, -3);
            using var focusPath = Theme.RoundedRect(inner, Math.Max(2, Math.Min(inner.Width, inner.Height) / 2));
            using var pen = new Pen(Color.FromArgb(160, foreground), 2);
            g.DrawPath(pen, focusPath);
        }

        TextRenderer.DrawText(g, Text, Font, rect, foreground,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
