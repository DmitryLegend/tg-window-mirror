using System.Diagnostics;

namespace TgWindowMirror;

sealed class MirrorForm : Form
{
    const int CloseHotkeyId = 1;
    readonly IntPtr source;
    readonly string sourceTitle;
    readonly bool clickThrough;
    readonly string? chatUrl;
    readonly Screen screen;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly System.Windows.Forms.Timer sessionTimer;
    ChatOverlayForm? chat;
    IntPtr thumbnail;

    public MirrorForm(IntPtr source, string title, bool topMost, bool clickThrough, string? chatUrl, Screen screen)
    {
        this.source = source;
        this.clickThrough = clickThrough;
        this.chatUrl = chatUrl;
        this.screen = screen;
        sourceTitle = title;
        Text = "Зеркало: " + title;
        StartPosition = FormStartPosition.Manual;
        Bounds = screen.WorkingArea;
        WindowState = FormWindowState.Maximized;
        BackColor = Color.Black;
        TopMost = topMost;
        MinimumSize = new Size(320, 200);

        sessionTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        sessionTimer.Tick += (_, _) =>
        {
            if (!Native.IsWindow(source)) { Close(); return; }
            TimeSpan elapsed = clock.Elapsed;
            Text = $"Зеркало: {sourceTitle} · {(elapsed.TotalHours >= 1 ? elapsed.ToString(@"h\:mm\:ss") : elapsed.ToString(@"mm\:ss"))}";
        };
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

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_HOTKEY)
        {
            Close();
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        sessionTimer.Start();
        if (clickThrough && !Native.RegisterHotKey(Handle, CloseHotkeyId, Native.MOD_CONTROL | Native.MOD_ALT, (uint)Keys.Q))
            MessageBox.Show(this, "Ctrl+Alt+Q занят другим приложением. Закрыть зеркало можно через Alt+Tab.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        int hr = Native.DwmRegisterThumbnail(Handle, source, out thumbnail);
        if (hr != 0)
        {
            MessageBox.Show(this, $"Не получилось захватить это окно (HRESULT 0x{hr:X8}).", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }
        UpdateThumbnail();
        if (chatUrl != null)
        {
            chat = new ChatOverlayForm(chatUrl, clickThrough, screen);
            chat.Show();
        }
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        UpdateThumbnail();
    }

    void UpdateThumbnail()
    {
        if (thumbnail == IntPtr.Zero) return;
        if (Native.DwmQueryThumbnailSourceSize(thumbnail, out var size) != 0 || size.cx <= 0 || size.cy <= 0) return;

        Rectangle area = ClientRectangle;
        double scale = Math.Min((double)area.Width / size.cx, (double)area.Height / size.cy);
        int width = (int)(size.cx * scale);
        int height = (int)(size.cy * scale);
        int left = area.X + (area.Width - width) / 2;
        int top = area.Y + (area.Height - height) / 2;

        var props = new Native.DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = Native.DWM_TNP_RECTDESTINATION | Native.DWM_TNP_VISIBLE | Native.DWM_TNP_SOURCECLIENTAREAONLY | Native.DWM_TNP_OPACITY,
            rcDestination = new Native.RECT { Left = left, Top = top, Right = left + width, Bottom = top + height },
            opacity = 255,
            fVisible = true,
            fSourceClientAreaOnly = true,
        };
        Native.DwmUpdateThumbnailProperties(thumbnail, ref props);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        sessionTimer.Stop();
        chat?.Close();
        if (clickThrough) Native.UnregisterHotKey(Handle, CloseHotkeyId);
        if (thumbnail != IntPtr.Zero)
        {
            Native.DwmUnregisterThumbnail(thumbnail);
            thumbnail = IntPtr.Zero;
        }
        base.OnFormClosed(e);
    }
}
