using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Tray;

internal enum MainPage { Activity, Folders, Options }

/// <summary>What the main window needs from the tray (TrayContext in real use, a stub for screenshots).</summary>
internal interface ITrayHost
{
    ServiceStatus? Status { get; }
    bool NotifyOnFix { get; set; }
    bool StartWithWindows { get; set; }
    Task ScanNowAsync();
    Task TogglePauseAsync();
    Task RefreshAsync();
    void ExitTray();
}

/// <summary>
/// The window behind the tray icon: live status and quick actions at the top,
/// then tabs for recent activity, watched folders, and options.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly ITrayHost _host;
    private readonly PictureBox _logo = new() { SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(48, 48), Margin = new Padding(0, 0, 12, 0) };
    private readonly Label _title = new() { Text = "Subtitle UTF-8 Fixer", AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
    private readonly Label _state = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 0) };
    private readonly Button _scan, _pause;
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, Padding = new Point(14, 5) };
    private readonly ActivityView _activity = new() { Dock = DockStyle.Fill };
    private readonly FoldersView _folders;
    private readonly CheckBox _notify = new() { Text = "Show a notification when subtitle files are fixed", AutoSize = true };
    private readonly CheckBox _startup = new() { Text = "Start the tray icon when I sign in to Windows", AutoSize = true };
    private readonly Label _info = Ui.Text("");
    private LogoState? _shownLogo;

    public MainForm(ITrayHost host)
    {
        _host = host;
        Text = "Subtitle UTF-8 Fixer";
        Icon = Logo.Icon(LogoState.Ok);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(760, 440);
        Size = new Size(1040, 600);
        Padding = new Padding(12);

        _title.Font = new Font(Font.FontFamily, 13f, FontStyle.Bold);
        _scan = Ui.Button("Scan all folders now", async (_, _) => await _host.ScanNowAsync());
        _pause = Ui.Button("Pause watching", async (_, _) => await _host.TogglePauseAsync());
        _folders = new FoldersView(_host.RefreshAsync) { Dock = DockStyle.Fill };

        // Header: logo | title + live status | actions
        var text = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Left };
        text.Controls.AddRange([_title, _state]);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), Anchor = AnchorStyles.Right };
        actions.Controls.AddRange([_scan, _pause]);
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 0, 0, 10) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(_logo, 0, 0);
        header.Controls.Add(text, 1, 0);
        header.Controls.Add(actions, 2, 0);

        _tabs.TabPages.Add(Page("Recent activity", _activity));
        _tabs.TabPages.Add(Page("Watched folders", _folders));
        _tabs.TabPages.Add(Page("Options", BuildOptions()));

        Controls.Add(Ui.Stack(1, header, _tabs));

        _notify.Checked = _host.NotifyOnFix;
        _startup.Checked = _host.StartWithWindows;
        _notify.CheckedChanged += (_, _) => _host.NotifyOnFix = _notify.Checked;
        _startup.CheckedChanged += (_, _) => { _host.StartWithWindows = _startup.Checked; _startup.Checked = _host.StartWithWindows; };

        Load += async (_, _) =>
        {
            ApplyStatus(_host.Status);
            await _folders.LoadAsync();
            await _activity.RefreshAsync(_host.Status);
        };
        FormClosing += (_, e) =>
        {
            if (!_folders.HasUnsavedChanges) return;
            var answer = MessageBox.Show(this, "You have unsaved folder changes. Close anyway and discard them?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer == DialogResult.No) { e.Cancel = true; ShowPage(MainPage.Folders); }
        };
    }

    public ActivityView Activity => _activity;
    public FoldersView Folders => _folders;

    public void ShowPage(MainPage page) => _tabs.SelectedIndex = (int)page;

    /// <summary>Called by the tray every few seconds with the latest service status (null = unreachable).</summary>
    public async void ApplyStatus(ServiceStatus? status)
    {
        var logo = TrayContext.LogoFor(status);
        if (_shownLogo != logo)
        {
            _shownLogo = logo;
            var old = _logo.Image;
            _logo.Image = Logo.Render(96, logo);
            old?.Dispose();
        }
        _state.Text = TrayContext.Describe(status);
        _state.ForeColor = logo switch
        {
            LogoState.Unreachable => Color.Firebrick,
            LogoState.Attention => Color.DarkOrange,
            _ => SystemColors.GrayText,
        };
        _scan.Enabled = status is { Paused: false };
        _pause.Enabled = status is not null;
        _pause.Text = status?.Paused == true ? "Resume watching" : "Pause watching";
        _info.Text =
            $"Service {(status is null ? "not running" : "version " + status.Version)}\n" +
            $"Settings:  {AppPaths.SettingsFile}\n" +
            $"Logs:        {AppPaths.LogDir}";

        _folders.ApplyStatus(status);
        await _activity.RefreshAsync(status);
    }

    private Control BuildOptions()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(4),
        };
        Label Heading(string t) => new() { Text = t, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 14, 0, 4) };

        var first = Heading("Notifications and startup");
        first.Margin = new Padding(0, 2, 0, 4);
        panel.Controls.Add(first);
        panel.Controls.Add(_notify);
        panel.Controls.Add(_startup);

        panel.Controls.Add(Heading("Files"));
        var openLogs = Ui.Button("Open log folder", (_, _) => TrayContext.OpenFolder(AppPaths.LogDir));
        var openData = Ui.Button("Open settings folder", (_, _) => TrayContext.OpenFolder(AppPaths.DataDir));
        openLogs.Margin = new Padding(0, 4, 0, 4);
        var fileButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        fileButtons.Controls.AddRange([openLogs, openData]);
        panel.Controls.Add(fileButtons);
        panel.Controls.Add(_info);

        panel.Controls.Add(Heading("Tray icon"));
        panel.Controls.Add(Ui.Text("Closing the tray icon doesn't stop the service: subtitles keep being fixed in the background.\n" +
                                   "The icon comes back the next time you sign in (if the option above is on)."));
        var exit = Ui.Button("Close tray icon", (_, _) => _host.ExitTray());
        exit.Margin = new Padding(0, 4, 0, 4);
        panel.Controls.Add(exit);
        return panel;
    }

    private static TabPage Page(string title, Control content)
    {
        var page = new TabPage(title) { Padding = new Padding(8), UseVisualStyleBackColor = true };
        content.Dock = DockStyle.Fill;
        page.Controls.Add(content);
        return page;
    }
}
