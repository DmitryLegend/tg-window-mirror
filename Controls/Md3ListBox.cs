using System.Drawing.Drawing2D;

namespace TgWindowMirror.Controls;

public sealed class Md3ListBox : ListBox
{
    int hoverIndex = -1;

    public Md3ListBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 40;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.SurfaceContainerLow;
        ForeColor = Theme.OnSurface;
        Font = Theme.BodyMedium;
        IntegralHeight = false;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 2, e.Bounds.Width - 8, e.Bounds.Height - 4);
        bool selected = (e.State & DrawItemState.Selected) != 0;

        using (var path = Theme.RoundedRect(rect, 10))
        {
            if (selected)
            {
                using var brush = new SolidBrush(Theme.SecondaryContainer);
                g.FillPath(brush, path);
            }
            else if (e.Index == hoverIndex)
            {
                Theme.FillStateLayer(g, Theme.OnSurface, path, 0.06);
            }
        }

        var textRect = new Rectangle(rect.X + 12, rect.Y, rect.Width - 24, rect.Height);
        TextRenderer.DrawText(g, Items[e.Index]?.ToString() ?? "", Font, textRect,
            selected ? Theme.OnSecondaryContainer : Theme.OnSurface,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = IndexFromPoint(e.Location);
        if (index != hoverIndex)
        {
            hoverIndex = index;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hoverIndex != -1)
        {
            hoverIndex = -1;
            Invalidate();
        }
    }
}
