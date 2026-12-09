using System.Drawing.Drawing2D;

namespace TgWindowMirror.Controls;

public sealed class Md3Card : Panel
{
    public int Radius { get; set; } = 16;

    public Md3Card()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.FillRounded(e.Graphics, Theme.SurfaceContainerLow, new Rectangle(0, 0, Width - 1, Height - 1), Radius);
    }
}
