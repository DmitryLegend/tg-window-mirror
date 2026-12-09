using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using TgWindowMirror.Controls;

namespace TgWindowMirror;

sealed class ChatOverlayForm : Form
{
    const int ResizeBorder = 6;
    const string TelegramUrl = "https://web.telegram.org/";

    readonly string url;
    readonly bool clickThrough;
    readonly WebView2 web = new() { Dock = DockStyle.Fill };

    public ChatOverlayForm(string url, bool clickThrough, Screen screen, Rectangle? savedBounds)
    {
        this.url = url;
        this.clickThrough = clickThrough;
        Text = "Чат";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        BackColor = Theme.SurfaceContainerLow;
        // рамка-«кольцо» вокруг контента: за неё окно тянется и ресайзится
        Padding = new Padding(ResizeBorder);

        if (savedBounds is { } bounds && bounds.Width >= 240 && bounds.Height >= 200 && screen.WorkingArea.IntersectsWith(bounds))
        {
            Bounds = bounds;
        }
        else
        {
            int width = Math.Min(420, screen.WorkingArea.Width / 3);
            Bounds = new Rectangle(screen.WorkingArea.Right - width - 12, screen.WorkingArea.Top + 12, width, screen.WorkingArea.Height - 24);
        }

        var header = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Theme.SurfaceContainerHigh };
        header.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            Native.ReleaseCapture();
            Native.SendMessage(Handle, 0x00A1 /* WM_NCLBUTTONDOWN */, (IntPtr)2 /* HTCAPTION */, IntPtr.Zero);
        };

        var label = new Label
        {
            Text = "ЧАТ",
            Dock = DockStyle.Left,
            AutoSize = false,
            Width = 80,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0),
            ForeColor = Theme.OnSurfaceVariant,
            Font = Theme.LabelSmall,
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
        };
        var home = new Md3Button { Text = "TG", Style = Md3ButtonStyle.Text, AutoSize = false, Size = new Size(36, 32), TabStop = false };
        var reload = new Md3Button { Text = "↻", Style = Md3ButtonStyle.Text, AutoSize = false, Size = new Size(36, 32), TabStop = false };
        var close = new Md3Button { Text = "×", Style = Md3ButtonStyle.Text, AutoSize = false, Size = new Size(36, 32), TabStop = false };
        home.Click += (_, _) => Navigate(TelegramUrl);
        reload.Click += (_, _) => web.CoreWebView2?.Reload();
        close.Click += (_, _) => Close();
        buttons.Controls.AddRange(new Control[] { home, reload, close });

        header.Controls.Add(label);
        header.Controls.Add(buttons);

        web.DefaultBackgroundColor = Theme.SurfaceContainerLow;
        Controls.Add(web);
        Controls.Add(header);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // без WS_EX_LAYERED: WebView2 не рендерится в layered-окне
            if (clickThrough) cp.ExStyle |= Native.WS_EX_TRANSPARENT;
            return cp;
        }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            // отдельная папка профиля: логин в Telegram переживает перезапуски и обновления exe
            string dataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TgWindowMirror", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(null, dataFolder);
            await web.EnsureCoreWebView2Async(environment);
            Navigate(url);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось открыть чат (WebView2 Runtime установлен?): " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Close();
        }
    }

    void Navigate(string target)
    {
        if (web.CoreWebView2 == null) return;
        web.Source = new Uri(target);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0084) // WM_NCHITTEST - ресайз за кольцо-рамку
        {
            long lp = m.LParam.ToInt64();
            Point point = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            bool left = point.X <= ResizeBorder;
            bool right = point.X >= ClientSize.Width - ResizeBorder;
            bool top = point.Y <= ResizeBorder;
            bool bottom = point.Y >= ClientSize.Height - ResizeBorder;
            if (left || right || top || bottom)
            {
                m.Result = (IntPtr)(top && left ? 13 : top && right ? 14 : bottom && left ? 16 : bottom && right ? 17
                    : left ? 10 : right ? 11 : top ? 12 : 15);
                return;
            }
        }
        base.WndProc(ref m);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }
}
