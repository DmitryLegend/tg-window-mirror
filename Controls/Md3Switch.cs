using System.Drawing.Drawing2D;

namespace TgWindowMirror.Controls;

public sealed class Md3Switch : CheckBox
{
    const int TrackWidth = 48;
    const int TrackHeight = 26;
    const int ThumbSize = 18;
    const int Gap = 10;

    readonly System.Windows.Forms.Timer animation;
    float position;
    bool hover;

    public Md3Switch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = Theme.BodyMedium;
        AutoSize = true;
        Cursor = Cursors.Hand;
        animation = new System.Windows.Forms.Timer { Interval = 15 };
        animation.Tick += (_, _) =>
        {
            float target = Checked ? 1f : 0f;
            const float step = 0.12f;
            if (Math.Abs(target - position) <= step)
            {
                position = target;
                animation.Stop();
            }
            else
            {
                position += Math.Sign(target - position) * step;
            }
            Invalidate();
        };
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        if (IsHandleCreated) animation.Start();
        else position = Checked ? 1f : 0f;
    }

    public override Size GetPreferredSize(Size proposedSize)
        => new(TrackWidth + Gap + TextRenderer.MeasureText(Text, Font).Width, 32);

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var track = new Rectangle(0, (Height - TrackHeight) / 2, TrackWidth, TrackHeight);
        using (var path = Theme.RoundedRect(track, TrackHeight / 2))
        {
            using var brush = new SolidBrush(Theme.Blend(Theme.SurfaceContainerHighest, Theme.Primary, position));
            g.FillPath(brush, path);
            if (hover) Theme.FillStateLayer(g, Theme.OnSurface, path, 0.08);
        }
        if (position < 0.5)
        {
            using var pen = new Pen(Theme.Outline, 2);
            g.DrawEllipse(pen, track.X + 1, track.Y + 1, track.Width - 3, track.Height - 3);
        }

        int travel = TrackWidth - ThumbSize - 8;
        int x = 4 + (int)Math.Round(travel * position);
        var thumb = new Rectangle(x, track.Top + (TrackHeight - ThumbSize) / 2, ThumbSize, ThumbSize);
        using (var brush = new SolidBrush(Theme.Blend(Theme.OnSurfaceVariant, Theme.OnPrimary, position)))
            g.FillEllipse(brush, thumb);

        TextRenderer.DrawText(g, Text, Font, new Rectangle(TrackWidth + Gap, 0, Width - TrackWidth - Gap, Height),
            Theme.OnSurface, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) animation.Dispose();
        base.Dispose(disposing);
    }
}
