using System.Drawing.Drawing2D;

namespace TgWindowMirror;

static class Theme
{
    public static readonly Color Surface = Hex("#141218");
    public static readonly Color SurfaceContainerLow = Hex("#1D1B20");
    public static readonly Color SurfaceContainer = Hex("#211F26");
    public static readonly Color SurfaceContainerHigh = Hex("#2B2930");
    public static readonly Color SurfaceContainerHighest = Hex("#36343B");
    public static readonly Color Primary = Hex("#D0BCFF");
    public static readonly Color OnPrimary = Hex("#381E72");
    public static readonly Color PrimaryContainer = Hex("#4F378B");
    public static readonly Color OnPrimaryContainer = Hex("#EADDFF");
    public static readonly Color SecondaryContainer = Hex("#4A4458");
    public static readonly Color OnSecondaryContainer = Hex("#E8DEF8");
    public static readonly Color Outline = Hex("#938F99");
    public static readonly Color OutlineVariant = Hex("#49454F");
    public static readonly Color OnSurface = Hex("#E6E0E9");
    public static readonly Color OnSurfaceVariant = Hex("#CAC4D0");
    public static readonly Color Error = Hex("#F2B8B5");

    public static readonly Font TitleLarge = new("Segoe UI Semibold", 15f);
    public static readonly Font TitleMedium = new("Segoe UI Semibold", 10.5f);
    public static readonly Font BodyMedium = new("Segoe UI", 9.75f);
    public static readonly Font LabelLarge = new("Segoe UI Semibold", 9.5f);
    public static readonly Font LabelSmall = new("Segoe UI", 8.25f);

    static Color Hex(string value) => ColorTranslator.FromHtml(value);

    public static GraphicsPath RoundedRect(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        int d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        if (d <= 0)
        {
            path.AddRectangle(rect);
            return path;
        }
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, Color color, Rectangle rect, int radius)
    {
        using var path = RoundedRect(rect, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void FillStateLayer(Graphics g, Color color, GraphicsPath path, double alpha)
    {
        using var brush = new SolidBrush(Color.FromArgb((int)(alpha * 255), color));
        g.FillPath(brush, path);
    }

    public static Color Blend(Color from, Color to, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (int)(from.A + (to.A - from.A) * t),
            (int)(from.R + (to.R - from.R) * t),
            (int)(from.G + (to.G - from.G) * t),
            (int)(from.B + (to.B - from.B) * t));
    }
}
