using System.Text;
using TgWindowMirror.Controls;

namespace TgWindowMirror;

sealed class MainForm : Form
{
    const int HeaderHeight = 64;
    const int ResizeBorder = 6;

    readonly AppSettings settings;

    readonly Md3ListBox windowList = new() { Dock = DockStyle.Fill };
    readonly WaveProgress wave = new();
    readonly Md3Button closeButton = new() { Text = "×", Style = Md3ButtonStyle.Text, AutoSize = false, Size = new Size(36, 36), TabStop = false };
    readonly Md3Button showButton = new() { Text = "Показать", Style = Md3ButtonStyle.Filled };
    readonly Md3Button refreshButton = new() { Text = "Обновить", Style = Md3ButtonStyle.Text };
    readonly Md3Switch topMostSwitch = new() { Text = "Поверх всех окон", Checked = true };
    readonly Md3Switch clickThroughSwitch = new() { Text = "Клики сквозные" };
    readonly Md3Switch clickHighlightSwitch = new() { Text = "Подсветка кликов" };
    readonly Md3Switch chatInMirrorSwitch = new() { Text = "Чат в зеркале", Checked = true };
    readonly Md3TextField chatUrlField = new() { PlaceholderText = "Ссылка на чат (twitch, t.me, ...)" };
    readonly Label presetHint = new()
    {
        Text = "F1–F9: пресеты окон · Shift+F1–F9: запомнить выбранное",
        AutoSize = true,
        Font = Theme.LabelSmall,
        ForeColor = Theme.OnSurfaceVariant,
        BackColor = Color.Transparent,
        Margin = new Padding(4, 8, 0, 0),
    };
    readonly System.Windows.Forms.Timer liveRefresh = new() { Interval = 2000 };

    ClickHighlighter? highlighter;

    public MainForm()
    {
        settings = AppSettings.Load();

        Text = "Зеркало окна";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(880, 560);
        MinimumSize = new Size(680, 460);
        BackColor = Theme.Surface;
        TransparencyKey = Theme.Surface;
        DoubleBuffered = true;
        MaximizeBox = false;
        Font = Theme.BodyMedium;
        Padding = new Padding(16, HeaderHeight + 18, 16, 16);

        BuildHeader();
        BuildContent();
        ApplySettings();
        RefreshWindows();

        highlighter = new ClickHighlighter();
        clickHighlightSwitch.CheckedChanged += (_, _) =>
        {
            if (clickHighlightSwitch.Checked) highlighter.Start();
            else highlighter.Stop();
        };
        if (clickHighlightSwitch.Checked) highlighter.Start();

        liveRefresh.Tick += (_, _) =>
        {
            if (!windowList.Focused) RefreshWindows();
        };
        liveRefresh.Start();
    }

    void BuildHeader()
    {
        closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        closeButton.Location = new Point(ClientSize.Width - 52, 12);
        closeButton.Click += (_, _) => Close();
        Controls.Add(closeButton);

        wave.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        wave.Bounds = new Rectangle(16, HeaderHeight, ClientSize.Width - 32, 10);
        Controls.Add(wave);
    }

    void BuildContent()
    {
        showButton.Click += (_, _) => ShowMirror();
        refreshButton.Click += (_, _) => RefreshWindows();
        windowList.DoubleClick += (_, _) => ShowMirror();

        var windowsLabel = new Label
        {
            Text = "ОКНА",
            AutoSize = true,
            Font = Theme.LabelSmall,
            ForeColor = Theme.OnSurfaceVariant,
            BackColor = Color.Transparent,
            Margin = new Padding(4, 0, 0, 6),
        };

        var listCard = new Md3Card { Dock = DockStyle.Fill, Padding = new Padding(8), Margin = new Padding(0) };
        listCard.Controls.Add(windowList);

        var buttonRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 10, 0, 0) };
        buttonRow.Controls.AddRange(new Control[] { showButton, refreshButton });

        var switches = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 6, 0, 0) };
        switches.Controls.AddRange(new Control[] { topMostSwitch, clickThroughSwitch, clickHighlightSwitch });

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = new Padding(0, 0, 8, 0) };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(windowsLabel, 0, 0);
        left.Controls.Add(listCard, 0, 1);
        left.Controls.Add(buttonRow, 0, 2);
        left.Controls.Add(switches, 0, 3);
        left.Controls.Add(presetHint, 0, 4);

        var chatLabel = new Label
        {
            Text = "ЧАТ",
            AutoSize = true,
            Font = Theme.LabelSmall,
            ForeColor = Theme.OnSurfaceVariant,
            BackColor = Color.Transparent,
            Margin = new Padding(4, 0, 0, 4),
        };

        var chatHint = new Label
        {
            Text = "Чат откроется поверх зеркала справа, как у\nтвич-стримеров. Если включены сквозные\nклики, чат только для чтения.",
            AutoSize = true,
            Font = Theme.LabelSmall,
            ForeColor = Theme.OnSurfaceVariant,
            BackColor = Color.Transparent,
            Margin = new Padding(4, 0, 0, 0),
        };

        var chatStack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Theme.SurfaceContainerLow };
        chatStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        chatStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        chatStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        chatStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        chatStack.Controls.Add(chatLabel, 0, 0);
        chatStack.Controls.Add(chatUrlField, 0, 1);
        chatStack.Controls.Add(chatInMirrorSwitch, 0, 2);
        chatStack.Controls.Add(chatHint, 0, 3);

        var chatCard = new Md3Card { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = new Padding(8, 0, 0, 0) };
        chatCard.Controls.Add(chatStack);

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        content.Controls.Add(left, 0, 0);
        content.Controls.Add(chatCard, 1, 0);
        Controls.Add(content);
    }

    void ApplySettings()
    {
        topMostSwitch.Checked = settings.TopMost;
        clickThroughSwitch.Checked = settings.ClickThrough;
        clickHighlightSwitch.Checked = settings.ClickHighlight;
        chatInMirrorSwitch.Checked = settings.ChatInMirror;
        chatUrlField.Text = settings.ChatUrl;
    }

    void RefreshWindows()
    {
        var selected = (windowList.SelectedItem as WindowEntry)?.Handle ?? IntPtr.Zero;
        var entries = new List<WindowEntry>();
        IntPtr shell = Native.GetShellWindow();
        uint ownPid = (uint)Environment.ProcessId;

        Native.EnumWindows((hwnd, _) =>
        {
            if (!Native.IsWindowVisible(hwnd) || hwnd == shell) return true;
            Native.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == ownPid) return true;
            int length = Native.GetWindowTextLength(hwnd);
            if (length == 0) return true;
            var text = new StringBuilder(length + 1);
            Native.GetWindowText(hwnd, text, text.Capacity);
            entries.Add(new WindowEntry(hwnd, text.ToString()));
            return true;
        }, IntPtr.Zero);

        windowList.BeginUpdate();
        windowList.Items.Clear();
        foreach (var entry in entries) windowList.Items.Add(entry);
        windowList.EndUpdate();

        SelectWindow(selected != IntPtr.Zero ? selected : FindByTitle(settings.LastWindowTitle));
    }

    IntPtr FindByTitle(string title)
    {
        if (title.Length == 0) return IntPtr.Zero;
        foreach (WindowEntry entry in windowList.Items)
            if (entry.Title == title) return entry.Handle;
        return IntPtr.Zero;
    }

    void SelectWindow(IntPtr handle)
    {
        for (int i = 0; i < windowList.Items.Count; i++)
        {
            if (((WindowEntry)windowList.Items[i]!).Handle == handle)
            {
                windowList.SelectedIndex = i;
                return;
            }
        }
        if (windowList.SelectedIndex < 0 && windowList.Items.Count > 0) windowList.SelectedIndex = 0;
    }

    void ShowMirror()
    {
        if (windowList.SelectedItem is not WindowEntry entry) return;
        settings.LastWindowTitle = entry.Title;
        string? chatUrl = null;
        if (chatInMirrorSwitch.Checked && chatUrlField.Text.Trim().Length > 0)
            chatUrl = NormalizeUrl(chatUrlField.Text);
        var mirror = new MirrorForm(entry.Handle, entry.Title, topMostSwitch.Checked, clickThroughSwitch.Checked, chatUrl, settings.Presets, Screen.FromControl(this));
        Hide();
        mirror.FormClosed += (_, _) => { Show(); Activate(); };
        mirror.Show();
    }

    static string NormalizeUrl(string url)
    {
        url = url.Trim();
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "https://" + url;
        return url;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        if (key >= Keys.F1 && key <= Keys.F9)
        {
            int index = (int)key - (int)Keys.F1;
            if ((keyData & Keys.Shift) == Keys.Shift) SavePreset(index);
            else SelectPreset(index);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void SavePreset(int index)
    {
        if (windowList.SelectedItem is not WindowEntry entry) return;
        while (settings.Presets.Count <= index) settings.Presets.Add("");
        settings.Presets[index] = entry.Title;
        presetHint.Text = $"F{index + 1}: сохранено - {entry.Title}";
    }

    void SelectPreset(int index)
    {
        if (index >= settings.Presets.Count || settings.Presets[index].Length == 0) return;
        string title = settings.Presets[index];
        IntPtr handle = FindByTitle(title);
        if (handle == IntPtr.Zero)
        {
            presetHint.Text = $"F{index + 1}: окно не найдено ({title})";
            return;
        }
        SelectWindow(handle);
        presetHint.Text = $"F{index + 1}: {title}";
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Glass.ApplyAcrylic(this);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        TextRenderer.DrawText(g, "Зеркало окна", Theme.TitleLarge, new Rectangle(20, 12, ClientSize.Width - 100, 30), Theme.OnSurface, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, "покажи любое окно в стриме Telegram", Theme.LabelSmall, new Rectangle(20, 42, ClientSize.Width - 100, 16), Theme.OnSurfaceVariant, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0084) // WM_NCHITTEST - drag и ресайз без рамки
        {
            long lp = m.LParam.ToInt64();
            Point point = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            bool left = point.X <= ResizeBorder;
            bool right = point.X >= ClientSize.Width - ResizeBorder;
            bool top = point.Y <= ResizeBorder;
            bool bottom = point.Y >= ClientSize.Height - ResizeBorder;
            m.Result = (IntPtr)(top && left ? 13 : top && right ? 14 : bottom && left ? 16 : bottom && right ? 17
                : left ? 10 : right ? 11 : top ? 12 : bottom ? 15
                : point.Y <= HeaderHeight ? 2 : 1);
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        settings.TopMost = topMostSwitch.Checked;
        settings.ClickThrough = clickThroughSwitch.Checked;
        settings.ClickHighlight = clickHighlightSwitch.Checked;
        settings.ChatInMirror = chatInMirrorSwitch.Checked;
        settings.ChatUrl = chatUrlField.Text;
        settings.Save();
        liveRefresh.Stop();
        highlighter?.Dispose();
        base.OnFormClosed(e);
    }

    sealed record WindowEntry(IntPtr Handle, string Title)
    {
        public override string ToString() => Title;
    }
}
