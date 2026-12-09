using System.Drawing.Drawing2D;

namespace TgWindowMirror.Controls;

public sealed class WaveProgress : Control
{
    readonly System.Windows.Forms.Timer animation;
    float phase;
    int value = -1;

    public WaveProgress()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = 10;
        animation = new System.Windows.Forms.Timer { Interval = 33 };
        animation.Tick += (_, _) =>
        {
            phase += 0.18f;
            Invalidate();
        };
    }

    /// -1 = бесконечная анимация, 0..100 = заполнение волной
    public int Value
    {
        get => value;
        set { this.value = Math.Clamp(value, -1, 100); Invalidate(); }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) animation.Start(); else animation.Stop();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (value >= 0)
        {
            int clipWidth = Width * value / 100;
            if (clipWidth <= 0) return;
            g.SetClip(new Rectangle(0, 0, clipWidth, Height));
        }

        DrawWave(g, Theme.Primary, 1f, 0);
        DrawWave(g, Color.FromArgb(120, Theme.Primary), 0.6f, 1.8f);
    }

    void DrawWave(Graphics g, Color color, float amplitudeScale, float phaseOffset)
    {
        float mid = Height / 2f;
        float amplitude = Math.Max(1f, Height / 2f - 1f) * amplitudeScale;
        using var pen = new Pen(color, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var points = new PointF[Math.Max(2, Width / 2 + 1)];
        for (int i = 0; i < points.Length; i++)
        {
            float x = i * 2;
            points[i] = new PointF(x, mid + MathF.Sin((x + phase * 40 + phaseOffset * 20) / 14f) * amplitude);
        }
        g.DrawLines(pen, points);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) animation.Dispose();
        base.Dispose(disposing);
    }
}
