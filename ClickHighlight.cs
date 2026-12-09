using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TgWindowMirror;

sealed class ClickHighlighter : IDisposable
{
    const int VkLeftButton = 0x01;
    readonly System.Windows.Forms.Timer poll = new() { Interval = 30 };
    bool wasDown;

    public ClickHighlighter()
    {
        poll.Tick += (_, _) =>
        {
            bool down = (Native.GetAsyncKeyState(VkLeftButton) & 0x8000) != 0;
            if (down && !wasDown) new RippleForm(Cursor.Position).Show();
            wasDown = down;
        };
    }

    public void Start() => poll.Start();
    public void Stop() => poll.Stop();
    public void Dispose() => poll.Dispose();
}

sealed class RippleForm : Form
{
    const int Size = 160;

    [StructLayout(LayoutKind.Sequential)]
    struct POINT
    {
        public int x;
        public int y;
    }

    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref Native.SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, IntPtr pblend, int dwFlags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

    readonly Bitmap bitmap = new(Size, Size, PixelFormat.Format32bppArgb);
    readonly System.Windows.Forms.Timer animation = new() { Interval = 15 };
    float progress;

    public RippleForm(Point center)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(center.X - Size / 2, center.Y - Size / 2, Size, Size);
        animation.Tick += (_, _) =>
        {
            progress += 0.04f;
            if (progress >= 1f)
            {
                animation.Stop();
                Close();
                return;
            }
            Render();
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | 0x08000000 /* WS_EX_NOACTIVATE */ | 0x80 /* WS_EX_TOOLWINDOW */;
            return cp;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Render();
        animation.Start();
    }

    void Render()
    {
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float radius = 10 + progress * 55;
            int alpha = (int)(210 * (1 - progress));
            using var pen = new Pen(Color.FromArgb(alpha, Theme.Primary), 3f);
            g.DrawEllipse(pen, Size / 2f - radius, Size / 2f - radius, radius * 2, radius * 2);
        }

        var data = bitmap.LockBits(new Rectangle(0, 0, Size, Size), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            var pixels = new byte[Size * Size * 4];
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            // UpdateLayeredWindow ждёт премультиплицированный альфа-канал
            for (int i = 0; i < pixels.Length; i += 4)
            {
                int a = pixels[i + 3];
                if (a == 0) continue;
                pixels[i] = (byte)(pixels[i] * a / 255);
                pixels[i + 1] = (byte)(pixels[i + 1] * a / 255);
                pixels[i + 2] = (byte)(pixels[i + 2] * a / 255);
            }
            Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memoryDc = CreateCompatibleDC(screenDc);
        IntPtr hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
        IntPtr old = SelectObject(memoryDc, hBitmap);
        try
        {
            var size = new Native.SIZE { cx = Size, cy = Size };
            var source = new POINT();
            var position = new POINT { x = Left, y = Top };
            UpdateLayeredWindow(Handle, screenDc, ref position, ref size, memoryDc, ref source, 0, IntPtr.Zero, 2 /* ULW_ALPHA */);
        }
        finally
        {
            SelectObject(memoryDc, old);
            DeleteObject(hBitmap);
            DeleteDC(memoryDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            animation.Dispose();
            bitmap.Dispose();
        }
        base.Dispose(disposing);
    }
}
