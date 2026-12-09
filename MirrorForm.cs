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
    readonly ThumbnailScene scene = new();

    string sceneTitle;
    ChatOverlayForm? chat;
    string? placeholder;
    string? statusNote;
    DateTime statusUntil;
    int dragIndex = -1;
    Point dragStart;
    Rectangle dragRegion;
    Rectangle dragDest;

    public MirrorForm(IReadOnlyList<(IntPtr Hwnd, string Title)> sources, bool topMost, bool clickThrough, string? chatUrl, AppSettings settings, Screen screen)
    {
        this.settings = settings;
        this.screen = screen;
        this.clickThrough = clickThrough;
        this.chatUrl = chatUrl;
        sceneTitle = sources.Count > 0 ? sources[0].Title : "нет источника";

        Text = "Зеркало: " + sceneTitle;
        StartPosition = FormStartPosition.Manual;
        Bounds = screen.WorkingArea;
        WindowState = FormWindowState.Maximized;
        BackColor = Color.Black;
        TopMost = topMost;
        MinimumSize = new Size(320, 200);
        KeyPreview = true;
        Cursor = clickThrough ? Cursors.Default : Cursors.Cross;

        scene.SetSources(sources);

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
        scene.SetDestination(Handle);
        scene.SetArea(ClientRectangle);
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
            if (settings.Presets[i].Count > 0)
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
                TrySwitchToPreset(id - PresetHotkeyBase);
                return;
            }
        }
        base.WndProc(ref m);
    }

    void OnSessionTick()
    {
        bool changed = scene.Poll();
        if (changed) Invalidate();
        if (scene.IsEmpty)
        {
            if (!TryAutoSwitch())
                SetPlaceholder("Источник закрыт.\nF1–F9: другой пресет · Esc: закрыть");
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
        Text = $"Зеркало: {sceneTitle} · {time}{note}";
    }

    void FlashStatus(string note)
    {
        statusNote = note;
        statusUntil = DateTime.Now.AddSeconds(3);
        UpdateTitle();
    }

    List<(IntPtr Hwnd, string Title)> ResolvePreset(int index)
    {
        if (index < 0 || index >= settings.Presets.Count) return new List<(IntPtr Hwnd, string Title)>();
        return Native.ResolveWindows(settings.Presets[index]);
    }

    bool TryAutoSwitch()
    {
        for (int i = 0; i < settings.Presets.Count; i++)
        {
            var resolved = ResolvePreset(i);
            if (resolved.Count == 0) continue;
            ApplySources(resolved);
            return true;
        }
        return false;
    }

    void TrySwitchToPreset(int index)
    {
        var resolved = ResolvePreset(index);
        if (resolved.Count == 0)
        {
            FlashStatus("пресет пуст или окна закрыты");
            return;
        }
        ApplySources(resolved);
        FlashStatus($"F{index + 1}");
    }

    void ApplySources(List<(IntPtr Hwnd, string Title)> sources)
    {
        scene.SetSources(sources);
        sceneTitle = sources[0].Title;
        ClearPlaceholder();
        Invalidate();
    }

    void SetPlaceholder(string message)
    {
        if (placeholder == message) return;
        placeholder = message;
        Invalidate();
    }

    void ClearPlaceholder()
    {
        if (placeholder == null) return;
        placeholder = null;
        Invalidate();
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        scene.SetArea(ClientRectangle);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int index = scene.TileIndexAt(e.Location);
        if (index < 0) return;
        dragIndex = index;
        dragRegion = scene.RegionAt(index);
        dragDest = scene.DestAt(index);
        dragStart = ThumbnailScene.MapToSource(e.Location, dragRegion, dragDest);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragIndex < 0) return;
        Point current = ThumbnailScene.MapToSource(e.Location, dragRegion, dragDest);
        var rect = Rectangle.FromLTRB(
            Math.Min(dragStart.X, current.X), Math.Min(dragStart.Y, current.Y),
            Math.Max(dragStart.X, current.X), Math.Max(dragStart.Y, current.Y));
        if (rect.Width >= 16 && rect.Height >= 16) scene.SetCrop(dragIndex, rect);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        dragIndex = -1;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        int index = scene.TileIndexAt(e.Location);
        if (index >= 0) scene.ResetCrop(index);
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
        if (placeholder != null)
        {
            TextRenderer.DrawText(e.Graphics, placeholder, Theme.TitleMedium, ClientRectangle, Theme.OnSurfaceVariant,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            return;
        }
        scene.Paint(e.Graphics);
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
        scene.Dispose();
        base.OnFormClosed(e);
    }
}
