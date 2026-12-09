using Microsoft.Web.WebView2.WinForms;
using TgWindowMirror.Controls;

namespace TgWindowMirror;

sealed class ChatOverlayForm : Form
{
    readonly string url;
    readonly bool clickThrough;
    readonly WebView2 web = new() { Dock = DockStyle.Fill };

    public ChatOverlayForm(string url, bool clickThrough, Screen screen)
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

        int width = Math.Min(420, screen.WorkingArea.Width / 3);
        Bounds = new Rectangle(screen.WorkingArea.Right - width - 12, screen.WorkingArea.Top + 12, width, screen.WorkingArea.Height - 24);

        var header = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Theme.SurfaceContainerHigh };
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
        var close = new Md3Button
        {
            Text = "×",
            Style = Md3ButtonStyle.Text,
            AutoSize = false,
            Size = new Size(32, 32),
            Dock = DockStyle.Right,
            TabStop = false,
        };
        close.Click += (_, _) => Close();
        header.Controls.Add(label);
        header.Controls.Add(close);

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
            await web.EnsureCoreWebView2Async();
            web.Source = new Uri(url);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось открыть чат: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Close();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }
}
