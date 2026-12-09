using System.Diagnostics;
using System.Drawing.Imaging;

namespace TgWindowMirror;

sealed class MirrorForm : Form
{
    const int CloseHotkeyId = 1;
    const int SnapshotHotkeyId = 2;
    const int PresetHotkeyBase = 100;

    readonly AppSettings settings;
    readonly Screen screen;
    readonly bool clickThrough;
    readonly string? chatUrl;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly System.Windows.Forms.Timer sessionTimer;

    IntPtr source;
    string sourceTitle;
    IntPtr thumbnail;
    ChatOverlayForm? chat;
    Rectangle crop = Rectangle.Empty;
    Rectangle shownRegion;
    Rectangle destRect;
    Size sourceSize;
    bool dragging;
    Point dragStart;
    Rectangle dragRegion;
    Rectangle dragDest;
    string? placeholder;
    string? statusNote;
    DateTime statusUntil;

    public MirrorForm(IntPtr source, string title, bool topMost, bool clickThrough, string? chatUrl, AppSettings settings, Screen screen)
    {
        this.source = source;
        sourceTitle = title;
        this.settings = settings;
        this.screen = screen;
        this.clickThrough = clickThrough;
        this.chatUrl = chatUrl;

        Text = "Зеркало: " + title;
        StartPosition = FormStartPosition.Manual;
        Bounds = screen.WorkingArea;
        WindowState = FormWindowState.Maximized;
        BackColor = Color.Black;
        TopMost = topMost;
        MinimumSize = new Size(320, 200);
        KeyPreview = true;
        Cursor = clickThrough ? Cursors.Default : Cursors.Cross;

        sessionTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        sessionTimer.Tick += (_, _) => OnSessionTick();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Glass.DarkTitleBar(this);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            if (clickThrough) cp.ExStyle |= Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED;
            return cp;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        sessionTimer.Start();
        RegisterHotkeys();
        if (Native.DwmRegisterThumbnail(Handle, source, out thumbnail) != 0)
        {
            MessageBox.Show(this, "Не получилось захватить это окно.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }
        UpdateThumbnail();
        if (chatUrl != null)
        {
            chat = new ChatOverlayForm(chatUrl, clickThrough, screen, settings.ChatOverlayBounds);
            chat.Show();
        }
    }

    void RegisterHotkeys()
    {
        if (clickThrough && !Native.RegisterHotKey(Handle, CloseHotkeyId, Native.MOD_CONTROL | Native.MOD_ALT, (uint)Keys.Q))
            MessageBox.Show(this, "Ctrl+Alt+Q занят другим приложением. Закрыть зеркало можно через Alt+Tab.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Native.RegisterHotKey(Handle, SnapshotHotkeyId, Native.MOD_CONTROL | Native.MOD_ALT, (uint)Keys.S);
        for (int i = 0; i < settings.Presets.Count && i < 9; i++)
            if (settings.Presets[i].Length > 0)
                Native.RegisterHotKey(Handle, PresetHotkeyBase + i, 0, (uint)Keys.F1 + (uint)i);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == CloseHotkeyId)
            {
                Close();
                return;
            }
            if (id == SnapshotHotkeyId)
            {
                SaveSnapshot();
                return;
            }
            if (id >= PresetHotkeyBase)
            {
                int index = id - PresetHotkeyBase;
                if (index < settings.Presets.Count) TrySwitchToPreset(settings.Presets[index]);
                return;
            }
        }
        base.WndProc(ref m);
    }

    void OnSessionTick()
    {
        if (!Native.IsWindow(source))
        {
            if (!TryAutoSwitch())
                SetPlaceholder("Источник закрыт.\nF1–F9: другой пресет · Esc: закрыть");
        }
        else if (Native.IsIconic(source))
        {
            SetPlaceholder("Источник свернут.\nРазверни окно - картинка вернётся.");
        }
        else
        {
            ClearPlaceholder();
        }
        UpdateTitle();
    }

    void UpdateTitle()
    {
        TimeSpan elapsed = clock.Elapsed;
        string time = elapsed.TotalHours >= 1 ? elapsed.ToString(@"h\:mm\:ss") : elapsed.ToString(@"mm\:ss");
        string note = statusNote != null && DateTime.Now < statusUntil ? " · " + statusNote : "";
        if (statusNote != null && DateTime.Now >= statusUntil) statusNote = null;
        Text = $"Зеркало: {sourceTitle} · {time}{note}";
    }

    void FlashStatus(string note)
    {
        statusNote = note;
        statusUntil = DateTime.Now.AddSeconds(3);
        UpdateTitle();
    }

    bool TryAutoSwitch()
    {
        foreach (string title in settings.Presets)
        {
            if (title.Length == 0) continue;
            IntPtr hwnd = Native.FindWindowByTitle(title);
            if (hwnd == IntPtr.Zero || hwnd == source || Native.IsIconic(hwnd)) continue;
            SwitchSource(hwnd, title);
            return true;
        }
        return false;
    }

    void TrySwitchToPreset(string title)
    {
        if (title.Length == 0) return;
        IntPtr hwnd = Native.FindWindowByTitle(title);
        if (hwnd == IntPtr.Zero)
        {
            FlashStatus("окно не найдено");
            return;
        }
        if (hwnd == source) return;
        SwitchSource(hwnd, title);
        FlashStatus("пресет: " + title);
    }

    void SwitchSource(IntPtr hwnd, string title)
    {
        source = hwnd;
        sourceTitle = title;
        crop = Rectangle.Empty;
        if (thumbnail != IntPtr.Zero)
        {
            Native.DwmUnregisterThumbnail(thumbnail);
            thumbnail = IntPtr.Zero;
        }
        if (Native.DwmRegisterThumbnail(Handle, source, out thumbnail) == 0)
        {
            placeholder = null;
            UpdateThumbnail();
            Invalidate();
        }
        else
        {
            thumbnail = IntPtr.Zero;
            SetPlaceholder("Не удалось захватить окно.");
        }
    }

    void SetPlaceholder(string message)
    {
        if (placeholder == message) return;
        placeholder = message;
        if (thumbnail != IntPtr.Zero)
        {
            var props = new Native.DWM_THUMBNAIL_PROPERTIES { dwFlags = Native.DWM_TNP_VISIBLE, fVisible = false };
            Native.DwmUpdateThumbnailProperties(thumbnail, ref props);
        }
        Invalidate();
    }

    void ClearPlaceholder()
    {
        if (placeholder == null) return;
        placeholder = null;
        UpdateThumbnail();
        Invalidate();
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        UpdateThumbnail();
    }

    void UpdateThumbnail()
    {
        if (thumbnail == IntPtr.Zero || placeholder != null) return;
        if (Native.DwmQueryThumbnailSourceSize(thumbnail, out var size) != 0 || size.cx <= 0 || size.cy <= 0) return;
        sourceSize = new Size(size.cx, size.cy);

        var full = new Rectangle(Point.Empty, sourceSize);
        shownRegion = crop.IsEmpty ? full : Rectangle.Intersect(crop, full);
        if (shownRegion.Width < 8 || shownRegion.Height < 8)
        {
            shownRegion = full;
            crop = Rectangle.Empty;
        }

        Rectangle area = ClientRectangle;
        double scale = Math.Min((double)area.Width / shownRegion.Width, (double)area.Height / shownRegion.Height);
        int width = Math.Max(1, (int)(shownRegion.Width * scale));
        int height = Math.Max(1, (int)(shownRegion.Height * scale));
        int left = area.X + (area.Width - width) / 2;
        int top = area.Y + (area.Height - height) / 2;
        destRect = new Rectangle(left, top, width, height);

        var props = new Native.DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = Native.DWM_TNP_RECTDESTINATION | Native.DWM_TNP_RECTSOURCE | Native.DWM_TNP_VISIBLE | Native.DWM_TNP_SOURCECLIENTAREAONLY | Native.DWM_TNP_OPACITY,
            rcDestination = ToRect(destRect),
            rcSource = ToRect(shownRegion),
            opacity = 255,
            fVisible = true,
            fSourceClientAreaOnly = true,
        };
        Native.DwmUpdateThumbnailProperties(thumbnail, ref props);
    }

    static Native.RECT ToRect(Rectangle r) => new() { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || thumbnail == IntPtr.Zero || placeholder != null) return;
        dragging = true;
        dragRegion = shownRegion;
        dragDest = destRect;
        dragStart = ToSource(e.Location, dragRegion, dragDest);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!dragging) return;
        Point current = ToSource(e.Location, dragRegion, dragDest);
        var rect = Rectangle.FromLTRB(
            Math.Min(dragStart.X, current.X), Math.Min(dragStart.Y, current.Y),
            Math.Max(dragStart.X, current.X), Math.Max(dragStart.Y, current.Y));
        rect = Rectangle.Intersect(rect, new Rectangle(Point.Empty, sourceSize));
        if (rect.Width >= 16 && rect.Height >= 16)
        {
            crop = rect;
            UpdateThumbnail();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        dragging = false;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        crop = Rectangle.Empty;
        UpdateThumbnail();
    }

    Point ToSource(Point client, Rectangle region, Rectangle dest)
    {
        if (dest.Width <= 0 || region.Width <= 0) return Point.Empty;
        double scale = (double)dest.Width / region.Width;
        return new Point(
            region.X + (int)((client.X - dest.X) / scale),
            region.Y + (int)((client.Y - dest.Y) / scale));
    }

    void SaveSnapshot()
    {
        try
        {
            using var bitmap = new Bitmap(Width, Height);
            using (var g = Graphics.FromImage(bitmap))
                g.CopyFromScreen(Location, Point.Empty, Size);
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "TgWindowMirror");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, $"mirror_{DateTime.Now:yyyyMMdd_HHmmss}.png");
            bitmap.Save(file, ImageFormat.Png);
            Clipboard.SetText(file);
            FlashStatus("снимок: " + Path.GetFileName(file));
        }
        catch (Exception ex)
        {
            FlashStatus("снимок не удался");
            MessageBox.Show(this, "Не удалось сохранить снимок: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (placeholder == null) return;
        TextRenderer.DrawText(e.Graphics, placeholder, Theme.TitleMedium, ClientRectangle, Theme.OnSurfaceVariant,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        sessionTimer.Stop();
        if (chat != null)
        {
            settings.ChatOverlayBounds = chat.Bounds;
            settings.Save();
            chat.Close();
            chat = null;
        }
        if (clickThrough) Native.UnregisterHotKey(Handle, CloseHotkeyId);
        Native.UnregisterHotKey(Handle, SnapshotHotkeyId);
        for (int i = 0; i < 9; i++) Native.UnregisterHotKey(Handle, PresetHotkeyBase + i);
        if (thumbnail != IntPtr.Zero)
        {
            Native.DwmUnregisterThumbnail(thumbnail);
            thumbnail = IntPtr.Zero;
        }
        base.OnFormClosed(e);
    }
}
