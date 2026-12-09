using System.Drawing.Drawing2D;

namespace TgWindowMirror.Controls;

/// Лента отдельных сообщений чата поверх зеркала.
public sealed class MessageFeed : Control
{
    sealed class Message
    {
        public string Sender = "";
        public string Text = "";
        public DateTime Time = DateTime.Now;
    }

    static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);
    static readonly Color[] Accents =
    {
        Theme.Primary,
        Theme.Error,
        ColorTranslator.FromHtml("#8AD8FF"),
        ColorTranslator.FromHtml("#FFD166"),
        ColorTranslator.FromHtml("#B8F28A"),
        ColorTranslator.FromHtml("#F7A8D8"),
    };

    readonly List<Message> messages = new();
    readonly System.Windows.Forms.Timer animation = new() { Interval = 250 };

    public MessageFeed()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = Theme.BodyMedium;
        animation.Tick += (_, _) =>
        {
            if (messages.RemoveAll(m => DateTime.Now - m.Time > Lifetime) > 0) Invalidate();
        };
        animation.Start();
    }

    public void Add(string sender, string text)
    {
        messages.Add(new Message { Sender = sender.Trim(), Text = text.Trim() });
        if (messages.Count > 40) messages.RemoveAt(0);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (messages.Count == 0)
        {
            TextRenderer.DrawText(g, "Сообщения чата появятся здесь", Theme.LabelSmall,
                new Rectangle(12, 12, Math.Max(10, Width - 24), 20), Theme.OnSurfaceVariant,
                TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            return;
        }

        int bubbleWidth = Math.Max(120, Width - 16);
        int textWidth = bubbleWidth - 20;
        int y = Height - 8;
        for (int i = messages.Count - 1; i >= 0 && y > 0; i--)
        {
            var message = messages[i];
            int senderHeight = message.Sender.Length > 0 ? TextRenderer.MeasureText(g, message.Sender, Theme.LabelLarge).Height : 0;
            Size textSize = TextRenderer.MeasureText(g, message.Text, Font, new Size(textWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int height = senderHeight + textSize.Height + 16;
            int top = y - height;
            var bubble = new Rectangle(8, top, bubbleWidth, height);

            double age = (DateTime.Now - message.Time).TotalSeconds;
            int alpha = age > Lifetime.TotalSeconds - 4 ? (int)(175 * Math.Max(0, (Lifetime.TotalSeconds - age) / 4)) : 175;
            Theme.FillRounded(g, Color.FromArgb(Math.Clamp(alpha, 0, 255), Theme.SurfaceContainerHigh), bubble, 12);

            int lineY = top + 8;
            if (message.Sender.Length > 0)
            {
                TextRenderer.DrawText(g, message.Sender, Theme.LabelLarge, new Rectangle(bubble.X + 10, lineY, textWidth, senderHeight),
                    AccentFor(message.Sender), TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                lineY += senderHeight;
            }
            TextRenderer.DrawText(g, message.Text, Font, new Rectangle(bubble.X + 10, lineY, textWidth, textSize.Height), Theme.OnSurface,
                TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            y = top - 6;
        }
    }

    static Color AccentFor(string sender)
    {
        int hash = 0;
        foreach (char c in sender) hash = hash * 31 + c;
        return Accents[(hash & 0x7FFFFFFF) % Accents.Length];
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) animation.Dispose();
        base.Dispose(disposing);
    }
}
