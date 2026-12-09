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
    readonly Md3Button refreshButton = new() { Text = "Обновить", Style = Md3ButtonStyle.Outlined, Dock = DockStyle.Fill };
    readonly Md3Switch topMostSwitch = new() { Text = "Поверх всех окон", Checked = true };
    readonly Md3Switch clickThroughSwitch = new() { Text = "Клики сквозные" };
    readonly Md3Switch chatInMirrorSwitch = new() { Text = "Чат в зеркале", Checked = true };
    readonly Md3TextField chatUrlField = new() { PlaceholderText = "https://web.telegram.org или ссылка на чат" };
    readonly Label previewTitle = new()
    {
        AutoSize = false,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = Theme.TitleMedium,
        ForeColor = Theme.OnSurface,
        BackColor = Color.Transparent,
        Text = "Окно не выбрано",
    };
    readonly Label previewSubtitle = new()
    {
        AutoSize = false,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.TopCenter,
        Font = Theme.BodyMedium,
        ForeColor = Theme.OnSurfaceVariant,
        BackColor = Color.Transparent,
        Text = "Выбери окно слева — зеркало откроется на весь экран,\nего можно расшарить в стриме Telegram.",
    };
    readonly Label presetHint = new()
    {
        Text = "F1–F9: пресеты · Shift+F1–F9: запомнить",
        AutoSize = true,
        Font = Theme.LabelSmall,
        ForeColor = Theme.OnSurfaceVariant,
        BackColor = Color.Transparent,
        MaximumSize = new Size(252, 0),
        Margin = new Padding(4, 8, 0, 0),
    };
    readonly System.Windows.Forms.Timer liveRefresh = new() { Interval = 2000 };

    public MainForm()
    {
        settings = AppSettings.Load();

        Text = "Зеркало окна";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1100, 620);
        MinimumSize = new Size(940, 520);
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
        windowList.SelectedIndexChanged += (_, _) => UpdatePreviewInfo();

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        content.Controls.Add(BuildSourcesCard(), 0, 0);
        content.Controls.Add(BuildPreviewCard(), 1, 0);
        content.Controls.Add(BuildChatCard(), 2, 0);
        Controls.Add(content);
    }

    Md3Card BuildSourcesCard()
    {
        var switches = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0, 8, 0, 0),
        };
        switches.Controls.AddRange(new Control[] { topMostSwitch, clickThroughSwitch });

        var stack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Theme.SurfaceContainerLow };
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.Controls.Add(SectionLabel("ИСТОЧНИКИ"), 0, 0);
        stack.Controls.Add(windowList, 0, 1);
        stack.Controls.Add(refreshButton, 0, 2);
        stack.Controls.Add(switches, 0, 3);
        stack.Controls.Add(presetHint, 0, 4);

        var card = new Md3Card { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = new Padding(0, 0, 8, 0) };
        card.Controls.Add(stack);
        return card;
    }

    Md3Card BuildPreviewCard()
    {
        showButton.Dock = DockStyle.Fill;
        showButton.Margin = new Padding(48, 10, 48, 0);

        var stack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Theme.SurfaceContainerLow };
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Theme.SurfaceContainerLow }, 0, 0);
        stack.Controls.Add(previewTitle, 0, 1);
        stack.Controls.Add(previewSubtitle, 0, 2);
        stack.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Theme.SurfaceContainerLow }, 0, 3);
        stack.Controls.Add(showButton, 0, 4);

        var card = new Md3Card { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = new Padding(0, 0, 8, 0) };
        card.Controls.Add(stack);
        return card;
    }

    Md3Card BuildChatCard()
    {
        var hint = new Label
        {
            Text = "Войди в Telegram прямо в оверлее (сессия запомнится) или вставь ссылку на чат. При сквозных кликах чат только для чтения.",
            AutoSize = true,
            Font = Theme.LabelSmall,
            ForeColor = Theme.OnSurfaceVariant,
            BackColor = Color.Transparent,
            MaximumSize = new Size(300, 0),
        };

        var stack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Theme.SurfaceContainerLow };
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stack.Controls.Add(SectionLabel("ЧАТ"), 0, 0);
        stack.Controls.Add(chatUrlField, 0, 1);
        stack.Controls.Add(chatInMirrorSwitch, 0, 2);
        stack.Controls.Add(hint, 0, 3);

        var card = new Md3Card { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = new Padding(0) };
        card.Controls.Add(stack);
        return card;
    }

    static Label SectionLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = Theme.LabelSmall,
        ForeColor = Theme.OnSurfaceVariant,
        BackColor = Color.Transparent,
        Margin = new Padding(4, 0, 0, 6),
    };

    void UpdatePreviewInfo()
    {
        if (windowList.SelectedItem is WindowEntry entry)
        {
            previewTitle.Text = entry.Title;
            showButton.Enabled = true;
        }
        else
        {
            previewTitle.Text = "Окно не выбрано";
            showButton.Enabled = false;
        }
    }

    void ApplySettings()
    {
        topMostSwitch.Checked = settings.TopMost;
        clickThroughSwitch.Checked = settings.ClickThrough;
        chatInMirrorSwitch.Checked = settings.ChatInMirror;
        chatUrlField.Text = settings.ChatUrl.Length > 0 ? settings.ChatUrl : "https://web.telegram.org";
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
        UpdatePreviewInfo();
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
        var mirror = new MirrorForm(entry.Handle, entry.Title, topMostSwitch.Checked, clickThroughSwitch.Checked, chatUrl, settings, Screen.FromControl(this));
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
        settings.ChatInMirror = chatInMirrorSwitch.Checked;
        settings.ChatUrl = chatUrlField.Text;
        settings.Save();
        liveRefresh.Stop();
        base.OnFormClosed(e);
    }

    sealed record WindowEntry(IntPtr Handle, string Title)
    {
        public override string ToString() => Title;
    }
}
