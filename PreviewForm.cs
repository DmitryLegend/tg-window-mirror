namespace TgWindowMirror;

/// Живое превью сцены внутри главного окна (дочернее top-level окно поверх панели превью:
/// DWM-превью умеет рисовать только в top-level окно).
sealed class PreviewForm : Form
{
    readonly ThumbnailScene scene = new();
    readonly System.Windows.Forms.Timer poll = new() { Interval = 1000 };

    public PreviewForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;

        poll.Tick += (_, _) =>
        {
            if (scene.Poll()) Invalidate();
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_TRANSPARENT | 0x08000000 /* WS_EX_NOACTIVATE */ | 0x80 /* WS_EX_TOOLWINDOW */;
            return cp;
        }
    }

    public void SetSources(IReadOnlyList<(IntPtr Hwnd, string Title)> sources)
    {
        scene.SetSources(sources);
        Invalidate();
    }

    public void SetArea(Rectangle screenBounds) => Bounds = screenBounds;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        scene.SetDestination(Handle);
        scene.SetArea(ClientRectangle);
        poll.Start();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        scene.SetArea(ClientRectangle);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (scene.IsEmpty)
        {
            TextRenderer.DrawText(e.Graphics, "Превью\nДобавь окно в источники", Theme.BodyMedium, ClientRectangle, Theme.OnSurfaceVariant,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            return;
        }
        scene.Paint(e.Graphics);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        poll.Stop();
        scene.Dispose();
        base.OnFormClosed(e);
    }
}
