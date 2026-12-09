using System.Diagnostics.CodeAnalysis;
using System.Drawing.Drawing2D;

namespace TgWindowMirror.Controls;

public sealed class Md3TextField : Panel
{
    readonly TextBox input = new()
    {
        BorderStyle = BorderStyle.None,
        Font = Theme.BodyMedium,
        BackColor = Theme.SurfaceContainerHigh,
        ForeColor = Theme.OnSurface,
    };

    public Md3TextField()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = 48;
        Padding = new Padding(14, 13, 14, 0);
        input.Dock = DockStyle.Fill;
        input.GotFocus += (_, _) => Invalidate();
        input.LostFocus += (_, _) => Invalidate();
        input.TextChanged += (_, _) => OnTextChanged(EventArgs.Empty);
        Controls.Add(input);
    }

    public string PlaceholderText
    {
        get => input.PlaceholderText;
        set => input.PlaceholderText = value;
    }

    [AllowNull]
    public override string Text
    {
        get => input.Text;
        set => input.Text = value;
    }

    public TextBox Input => input;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, 10);
        using (var brush = new SolidBrush(Theme.SurfaceContainerHigh))
            g.FillPath(brush, path);
        if (input.Focused)
        {
            using var pen = new Pen(Theme.Primary, 2);
            g.DrawPath(pen, path);
        }
        base.OnPaint(e);
    }
}
