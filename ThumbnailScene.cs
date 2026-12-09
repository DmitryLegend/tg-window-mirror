using System.Drawing;

namespace TgWindowMirror;

/// Несколько окон в одном окне назначения: сетка DWM-превью с кропом по каждому источнику.
sealed class ThumbnailScene : IDisposable
{
    sealed class Item
    {
        public IntPtr Hwnd;
        public string Title = "";
        public IntPtr Thumb;
        public Rectangle Crop;
        public Size SourceSize;
        public Rectangle Tile;
        public Rectangle Dest;
        public bool Hidden;
    }

    const int Gap = 4;
    readonly List<Item> items = new();
    IntPtr destination;
    Rectangle area;

    public bool IsEmpty => items.Count == 0;

    public void SetDestination(IntPtr hwnd) => destination = hwnd;

    public void SetArea(Rectangle value)
    {
        area = value;
        Layout();
    }

    public void SetSources(IReadOnlyList<(IntPtr Hwnd, string Title)> sources)
    {
        for (int i = items.Count - 1; i >= 0; i--)
            if (!sources.Any(s => s.Hwnd == items[i].Hwnd))
                RemoveItem(i);

        var ordered = new List<Item>();
        foreach (var (hwnd, title) in sources)
        {
            var item = items.Find(i => i.Hwnd == hwnd) ?? new Item { Hwnd = hwnd };
            item.Title = title;
            ordered.Add(item);
        }
        items.Clear();
        items.AddRange(ordered);
        Layout();
    }

    void RemoveItem(int index)
    {
        var item = items[index];
        if (item.Thumb != IntPtr.Zero) Native.DwmUnregisterThumbnail(item.Thumb);
        items.RemoveAt(index);
    }

    public void Layout()
    {
        if (destination == IntPtr.Zero) return;
        Rectangle[] tiles = Grid(items.Count, area);
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.Thumb == IntPtr.Zero && Native.DwmRegisterThumbnail(destination, item.Hwnd, out item.Thumb) != 0)
            {
                item.Thumb = IntPtr.Zero;
                continue;
            }
            if (Native.DwmQueryThumbnailSourceSize(item.Thumb, out var size) != 0 || size.cx <= 0 || size.cy <= 0) continue;
            item.SourceSize = new Size(size.cx, size.cy);
            item.Tile = tiles[i];

            var full = new Rectangle(Point.Empty, item.SourceSize);
            Rectangle region = item.Crop.IsEmpty ? full : Rectangle.Intersect(item.Crop, full);
            if (region.Width < 8 || region.Height < 8)
            {
                region = full;
                item.Crop = Rectangle.Empty;
            }
            item.Dest = FitLetterbox(region.Size, item.Tile);

            var props = new Native.DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = Native.DWM_TNP_RECTDESTINATION | Native.DWM_TNP_RECTSOURCE | Native.DWM_TNP_VISIBLE
                    | Native.DWM_TNP_SOURCECLIENTAREAONLY | Native.DWM_TNP_OPACITY,
                rcDestination = ToRect(item.Dest),
                rcSource = ToRect(region),
                opacity = 255,
                fVisible = !item.Hidden,
                fSourceClientAreaOnly = true,
            };
            Native.DwmUpdateThumbnailProperties(item.Thumb, ref props);
        }
    }

    /// Проверяет закрытые/свернутые окна. true - что-то изменилось, нужен перерисовать.
    public bool Poll()
    {
        bool changed = false;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i];
            if (!Native.IsWindow(item.Hwnd))
            {
                RemoveItem(i);
                changed = true;
                continue;
            }
            bool minimized = Native.IsIconic(item.Hwnd);
            if (item.Hidden != minimized)
            {
                item.Hidden = minimized;
                changed = true;
            }
        }
        if (changed) Layout();
        return changed;
    }

    public int TileIndexAt(Point point)
    {
        for (int i = 0; i < items.Count; i++)
            if (items[i].Tile.Contains(point)) return i;
        return -1;
    }

    public Rectangle DestAt(int index) => items[index].Dest;

    public Rectangle RegionAt(int index)
    {
        var item = items[index];
        var full = new Rectangle(Point.Empty, item.SourceSize);
        return item.Crop.IsEmpty ? full : Rectangle.Intersect(item.Crop, full);
    }

    public void SetCrop(int index, Rectangle crop)
    {
        items[index].Crop = crop;
        Layout();
    }

    public void ResetCrop(int index)
    {
        items[index].Crop = Rectangle.Empty;
        Layout();
    }

    public static Point MapToSource(Point client, Rectangle region, Rectangle dest)
    {
        if (dest.Width <= 0 || region.Width <= 0) return Point.Empty;
        double scale = (double)dest.Width / region.Width;
        return new Point(
            region.X + (int)((client.X - dest.X) / scale),
            region.Y + (int)((client.Y - dest.Y) / scale));
    }

    public void Paint(Graphics g)
    {
        foreach (var item in items)
        {
            if (!item.Hidden) continue;
            TextRenderer.DrawText(g, item.Title + "\n(свернуто)", Theme.BodyMedium, item.Tile,
                Theme.OnSurfaceVariant,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }
    }

    public void Dispose()
    {
        for (int i = items.Count - 1; i >= 0; i--) RemoveItem(i);
        destination = IntPtr.Zero;
    }

    static Rectangle FitLetterbox(Size source, Rectangle target)
    {
        if (source.Width <= 0 || source.Height <= 0) return target;
        double scale = Math.Min((double)target.Width / source.Width, (double)target.Height / source.Height);
        int width = Math.Max(1, (int)(source.Width * scale));
        int height = Math.Max(1, (int)(source.Height * scale));
        return new Rectangle(
            target.X + (target.Width - width) / 2,
            target.Y + (target.Height - height) / 2,
            width, height);
    }

    static Rectangle[] Grid(int count, Rectangle bounds)
    {
        if (count <= 0) return Array.Empty<Rectangle>();
        int columns = count == 1 ? 1 : (int)Math.Ceiling(Math.Sqrt(count));
        int rows = (int)Math.Ceiling(count / (double)columns);
        int cellWidth = Math.Max(1, bounds.Width / columns);
        int cellHeight = Math.Max(1, bounds.Height / rows);
        var tiles = new Rectangle[count];
        for (int i = 0; i < count; i++)
        {
            int col = i % columns;
            int row = i / columns;
            tiles[i] = new Rectangle(
                bounds.X + col * cellWidth + Gap,
                bounds.Y + row * cellHeight + Gap,
                Math.Max(1, cellWidth - Gap * 2),
                Math.Max(1, cellHeight - Gap * 2));
        }
        return tiles;
    }

    static Native.RECT ToRect(Rectangle r) => new() { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
}
