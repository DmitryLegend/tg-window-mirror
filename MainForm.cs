using System.Text;

namespace TgWindowMirror;

sealed class MainForm : Form
{
    readonly ListBox windowList = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    readonly CheckBox topMostBox = new() { Text = "Поверх всех окон", Checked = true, AutoSize = true, Margin = new Padding(16, 7, 0, 0) };
    readonly CheckBox clickThroughBox = new() { Text = "Клики сквозные", AutoSize = true, Margin = new Padding(16, 7, 0, 0) };
    readonly Button refreshButton = new() { Text = "Обновить", AutoSize = true };
    readonly Button showButton = new() { Text = "Показать", AutoSize = true };

    public MainForm()
    {
        Text = "Окно для стрима";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(520, 380);
        MinimumSize = new Size(380, 260);

        showButton.Click += (_, _) => ShowMirror();
        refreshButton.Click += (_, _) => RefreshWindows();
        windowList.DoubleClick += (_, _) => ShowMirror();

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(4),
        };
        buttons.Controls.AddRange(new Control[] { showButton, refreshButton, topMostBox, clickThroughBox });

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(windowList, 0, 0);
        layout.Controls.Add(buttons, 0, 1);
        Controls.Add(layout);

        RefreshWindows();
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

        for (int i = 0; i < windowList.Items.Count; i++)
        {
            if (((WindowEntry)windowList.Items[i]!).Handle == selected)
            {
                windowList.SelectedIndex = i;
                break;
            }
        }
        if (windowList.SelectedIndex < 0 && windowList.Items.Count > 0) windowList.SelectedIndex = 0;
    }

    void ShowMirror()
    {
        if (windowList.SelectedItem is not WindowEntry entry) return;
        var mirror = new MirrorForm(entry.Handle, entry.Title, topMostBox.Checked, clickThroughBox.Checked, Screen.FromControl(this));
        Hide();
        mirror.FormClosed += (_, _) => { Show(); Activate(); };
        mirror.Show();
    }

    sealed record WindowEntry(IntPtr Handle, string Title)
    {
        public override string ToString() => Title;
    }
}
