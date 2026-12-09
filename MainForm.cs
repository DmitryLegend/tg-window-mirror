using System.Text;
using TgWindowMirror.Controls;

namespace TgWindowMirror;

sealed class MainForm : Form
{
    const int HeaderHeight = 64;
    const int ResizeBorder = 6;

    readonly AppSettings settings;
    readonly PreviewForm preview = new();

    readonly Md3ListBox sceneList = new() { Dock = DockStyle.Fill };
    readonly Md3ListBox windowList = new() { Dock = DockStyle.Fill };
    readonly Panel previewArea = new() { Dock = DockStyle.Fill, BackColor = Theme.SurfaceContainerHighest };
    readonly Md3Button addButton = new() { Text = "+", Style = Md3ButtonStyle.Tonal, AutoSize = false, Size = new Size(44, 34) };
    readonly Md3Button removeButton = new() { Text = "−", Style = Md3ButtonStyle.Text, AutoSize = false, Size = new Size(44, 34) };
    readonly Md3Button refreshButton = new() { Text = "Обновить", Style = Md3ButtonStyle.Outlined, Dock = DockStyle.Fill };
    readonly Md3Button startButton = new() { Text = "Начать зеркало", Style = Md3ButtonStyle.Filled };
    readonly Md3Button closeButton = new() { Text = "×", Style = Md3ButtonStyle.Text, AutoSize = false, Size = new Size(36, 36), TabStop = false };
    readonly Md3Switch topMostSwitch = new() { Text = "Поверх всех окон", Checked = true };
    readonly Md3Switch clickThroughSwitch = new() { Text = "Клики сквозные" };
    readonly Md3Switch chatInMirrorSwitch = new() { Text = "Чат в зеркале", Checked = true };
    readonly Md3TextField chatUrlField = new() { PlaceholderText = "https://web.telegram.org или ссылка на чат" };
    readonly Label presetHint = new()
    {
        Text = "F1–F9: сцены · Shift+F1–F9: сохранить",
        AutoSize = true,
        Font = Theme.LabelSmall,
        ForeColor = Theme.OnSurfaceVariant,
        BackColor = Color.Transparent,
        Margin = new Padding(16, 10, 0, 0),
    };
    readonly System.Windows.Forms.Timer liveRefresh = new() { Interval = 2000 };

    public MainForm()
    {
        settings = AppSettings.Load();

        Text = "Зеркало окна";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1240, 720);
        MinimumSize = new Size(1000, 600);
        BackColor = Theme.Surface;
        TransparencyKey = Theme.Surface;
        DoubleBuffered = true;
        MaximizeBox = false;
        Font = Theme.BodyMedium;
        Padding = new Padding(16, HeaderHeight + 18, 16, 16);

        preview.Owner = this;

        BuildHeader();
        BuildContent();
        ApplySettings();
        RefreshWindows();
        UpdateSceneList();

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
    }

    void BuildContent()
    {
        startButton.Click += (_, _) => ShowMirror();
        addButton.Click += (_, _) => AddSelectedWindow();
        removeButton.Click += (_, _) => RemoveSelectedSceneItem();
        refreshButton.Click += (_, _) => RefreshWindows();
        windowList.DoubleClick += (_, _) => AddSelectedWindow();

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2 };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        content.Controls.Add(BuildSourcesCard(), 0, 0);
        content.Controls.Add(BuildPreviewCard(), 1, 0);
        content.Controls.Add(BuildChatCard(), 2, 0);

        var bar = BuildControlBar();
        content.Controls.Add(bar, 0, 1);
        content.SetColumnSpan(bar, 3);
        Controls.Add(content);
    }

    Md3Card BuildSourcesCard()
    {
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 12) };
        buttons.Controls.AddRange(new Control[] { addButton, removeButton });

        var stack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Theme.SurfaceContainerLow };
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.Controls.Add(SectionLabel("СЦЕНА"), 0, 0);
        stack.Controls.Add(sceneList, 0, 1);
        stack.Controls.Add(buttons, 0, 2);
        stack.Controls.Add(SectionLabel("ОКНА"), 0, 3);
        stack.Controls.Add(windowList, 0, 4);
        stack.Controls.Add(refreshButton, 0, 5);

        var card = new Md3Card { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = new Padding(0, 0, 8, 0) };
        card.Controls.Add(stack);
        return card;
    }

    Md3Card BuildPreviewCard()
    {
        var stack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.SurfaceContainerLow };
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stack.Controls.Add(SectionLabel("ПРЕВЬЮ"), 0, 0);
        stack.Controls.Add(previewArea, 0, 1);

        var card = new Md3Card { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = new Padding(0, 0, 8, 0) };
        card.Controls.Add(stack);
        return card;
    }

    Md3Card BuildChatCard()
    {
        var hint = new Label
        {
            Text = "Сообщения из чата показываются лентой поверх зеркала. Войди в Telegram в оверлее (сессия запомнится). При сквозных кликах чат только для чтения.",
            AutoSize = true,
            Font = Theme.LabelSmall,
            ForeColor = Theme.OnSurfaceVariant,
            BackColor = Color.Transparent,
            MaximumSize = new Size(290, 0),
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

    Control BuildControlBar()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 0) };
        bar.Controls.AddRange(new Control[] { startButton, topMostSwitch, clickThroughSwitch, presetHint });
        return bar;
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

        SelectWindow(selected);
        UpdatePreviewSources();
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

    void AddSelectedWindow()
    {
        if (windowList.SelectedItem is not WindowEntry entry) return;
        if (settings.Scene.Contains(entry.Title)) return;
        settings.Scene.Add(entry.Title);
        UpdateSceneList();
        sceneList.SelectedIndex = sceneList.Items.Count - 1;
    }

    void RemoveSelectedSceneItem()
    {
        if (sceneList.SelectedIndex < 0) return;
        settings.Scene.RemoveAt(sceneList.SelectedIndex);
        UpdateSceneList();
    }

    void UpdateSceneList()
    {
        sceneList.BeginUpdate();
        sceneList.Items.Clear();
        foreach (string title in settings.Scene) sceneList.Items.Add(title);
        sceneList.EndUpdate();
        UpdatePreviewSources();
    }

    void UpdatePreviewSources()
    {
        var sources = Native.ResolveWindows(settings.Scene);
        preview.SetSources(sources);
    }

    void ShowMirror()
    {
        var sources = Native.ResolveWindows(settings.Scene);
        if (sources.Count == 0)
        {
            presetHint.Text = "Сцена пуста - добавь окна в источниках";
            return;
        }
        string? chatUrl = null;
        if (chatInMirrorSwitch.Checked && chatUrlField.Text.Trim().Length > 0)
            chatUrl = NormalizeUrl(chatUrlField.Text);
        var mirror = new MirrorForm(sources, topMostSwitch.Checked, clickThroughSwitch.Checked, chatUrl, settings, Screen.FromControl(this));
        preview.Hide();
        Hide();
        mirror.FormClosed += (_, _) =>
        {
            Show();
            Activate();
            preview.Show();
            PositionPreview();
        };
        mirror.Show();
    }

    static string NormalizeUrl(string url)
    {
        url = url.Trim();
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "https://" + url;
        return url;
    }

    void PositionPreview()
    {
        if (!Visible || !preview.Visible) return;
        preview.SetArea(previewArea.RectangleToScreen(previewArea.ClientRectangle));
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        preview.Show();
        PositionPreview();
    }

    protected override void OnMove(EventArgs e)
    {
        base.OnMove(e);
        PositionPreview();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        PositionPreview();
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
        while (settings.Presets.Count <= index) settings.Presets.Add(new List<string>());
        settings.Presets[index] = new List<string>(settings.Scene);
        presetHint.Text = $"F{index + 1}: сцена сохранена ({settings.Scene.Count})";
    }

    void SelectPreset(int index)
    {
        if (index >= settings.Presets.Count || settings.Presets[index].Count == 0) return;
        settings.Scene = new List<string>(settings.Presets[index]);
        UpdateSceneList();
        presetHint.Text = $"F{index + 1}: {settings.Scene.Count} источник(ов)";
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
