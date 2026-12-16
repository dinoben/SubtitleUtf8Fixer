using System.Diagnostics;
using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Tray;

/// <summary>The tray icon, its menu, the main window, and the polling loop that talks to the service.</summary>
internal sealed class TrayContext : ApplicationContext, ITrayHost
{
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _statusItem = new() { Enabled = false };
    private readonly ToolStripMenuItem _scanItem;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _notifyItem;
    private readonly ToolStripMenuItem _startupItem;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 3000 };
    private readonly TrayPreferences _prefs = TrayPreferences.Load();

    private long? _lastSeenActivityId;
    private bool _toldNoFolders;
    private MainPage _balloonPage = MainPage.Activity;
    private bool _polling;
    private MainForm? _main;

    public TrayContext()
    {
        var open = new ToolStripMenuItem("Open Subtitle UTF-8 Fixer", null, (_, _) => ShowMain(null));
        open.Font = new Font(open.Font, FontStyle.Bold);
        _scanItem = new ToolStripMenuItem("Scan all folders now", null, async (_, _) => await ScanNowAsync());
        _pauseItem = new ToolStripMenuItem("Pause watching", null, async (_, _) => await TogglePauseAsync());
        _notifyItem = new ToolStripMenuItem("Notify when files are fixed", null, (_, _) => NotifyOnFix = !NotifyOnFix)
            { Checked = _prefs.NotifyOnFix };
        _startupItem = new ToolStripMenuItem("Start tray with Windows", null, (_, _) => StartWithWindows = !StartWithWindows)
            { Checked = StartupRegistration.IsEnabled() };

        var menu = new ContextMenuStrip();
        menu.Items.AddRange(
        [
            open,
            _statusItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Recent activity…", null, (_, _) => ShowMain(MainPage.Activity)),
            new ToolStripMenuItem("Watched folders…", null, (_, _) => ShowMain(MainPage.Folders)),
            new ToolStripMenuItem("Options…", null, (_, _) => ShowMain(MainPage.Options)),
            new ToolStripSeparator(),
            _scanItem,
            _pauseItem,
            new ToolStripSeparator(),
            _notifyItem,
            _startupItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Close tray icon (service keeps running)", null, (_, _) => ExitTray()),
        ]);

        _icon = new NotifyIcon
        {
            ContextMenuStrip = menu,
            Icon = Logo.Icon(LogoState.Unreachable),
            Text = "Subtitle UTF-8 Fixer",
            Visible = true,
        };
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowMain(null); };
        _icon.BalloonTipClicked += (_, _) => ShowMain(_balloonPage);

        ApplyStatus(null);
        _timer.Tick += async (_, _) => await PollAsync();
        _timer.Start();
        _ = PollAsync();
    }

    // ---- ITrayHost ----

    public ServiceStatus? Status { get; private set; }

    public bool NotifyOnFix
    {
        get => _prefs.NotifyOnFix;
        set
        {
            _prefs.NotifyOnFix = value;
            _prefs.Save();
            _notifyItem.Checked = value;
        }
    }

    public bool StartWithWindows
    {
        get => StartupRegistration.IsEnabled();
        set
        {
            StartupRegistration.Set(value);
            _startupItem.Checked = StartupRegistration.IsEnabled();
        }
    }

    public Task ScanNowAsync() => SendAsync(PipeCommand.ScanNow);

    public Task TogglePauseAsync() => SendAsync(Status?.Paused == true ? PipeCommand.Resume : PipeCommand.Pause);

    public Task RefreshAsync() => PollAsync();

    public void ExitTray() => ExitThread();

    // ---- status ----

    public static LogoState LogoFor(ServiceStatus? s) =>
        s is null ? LogoState.Unreachable
        : s.Paused ? LogoState.Paused
        : s.NeedsAttention > 0 || s.Folders.Any(f => f.Enabled && !f.Exists) ? LogoState.Attention
        : LogoState.Ok;

    public static string Describe(ServiceStatus? s)
    {
        if (s is null) return "The service isn't running. Subtitles aren't being fixed until it starts again.";
        int watching = s.Folders.Count(f => f.Watching);
        int missing = s.Folders.Count(f => f.Enabled && !f.Exists);
        string state = s.Paused ? "Paused"
            : s.Scanning ? $"Working… ({s.QueueLength} queued)"
            : $"Watching {watching} folder{(watching == 1 ? "" : "s")}";
        return $"{state} · {s.CreatedToday} fixed today"
               + (s.NeedsAttention > 0 ? $" · {s.NeedsAttention} need attention" : "")
               + (missing > 0 ? $" · {missing} folder(s) missing" : "");
    }

    private async Task PollAsync()
    {
        if (_polling) return;
        _polling = true;
        try
        {
            var response = await PipeClient.SendAsync(new PipeRequest { Command = PipeCommand.GetStatus }, 1000);
            ApplyStatus(response.Status);
            if (response.Status is { } status)
            {
                if (status.Folders.Count == 0 && !_toldNoFolders)
                {
                    // Fresh install: nothing is watched until folders are chosen.
                    _toldNoFolders = true;
                    _balloonPage = MainPage.Folders;
                    _icon.ShowBalloonTip(10000, "Choose folders to watch",
                        "Subtitle UTF-8 Fixer isn't watching any folders yet. Click here to add your movie and TV folders.", ToolTipIcon.Info);
                }
                await NotifyNewActivityAsync(status.LastActivityId);
            }
        }
        catch (Exception)
        {
            ApplyStatus(null);
        }
        finally { _polling = false; }
    }

    private async Task NotifyNewActivityAsync(long lastId)
    {
        if (_lastSeenActivityId is null || lastId < _lastSeenActivityId)
        {
            // First contact (or the service restarted): don't replay old work as notifications.
            _lastSeenActivityId = lastId;
            return;
        }
        if (lastId == _lastSeenActivityId) return;

        var response = await PipeClient.SendAsync(new PipeRequest { Command = PipeCommand.GetActivity, SinceId = _lastSeenActivityId.Value });
        _lastSeenActivityId = lastId;
        if (!_prefs.NotifyOnFix || response.Activity is not { Count: > 0 } entries) return;
        _balloonPage = MainPage.Activity;

        var created = entries.Where(e => e.Action == ProcessAction.Created).ToList();
        var problems = entries.Count(e => e.Action is ProcessAction.Skipped or ProcessAction.Failed);
        if (created.Count == 1)
            _icon.ShowBalloonTip(5000, "Subtitle fixed", Path.GetFileName(created[0].OutputPath) ?? "", ToolTipIcon.Info);
        else if (created.Count > 1)
            _icon.ShowBalloonTip(5000, "Subtitles fixed", $"{created.Count} subtitle files were converted to UTF-8.", ToolTipIcon.Info);
        else if (problems > 0)
            _icon.ShowBalloonTip(5000, "Subtitles need attention",
                $"{problems} subtitle file(s) could not be fixed automatically. Click for details.", ToolTipIcon.Warning);
    }

    private void ApplyStatus(ServiceStatus? status)
    {
        Status = status;
        _scanItem.Enabled = status is { Paused: false };
        _pauseItem.Enabled = status is not null;
        _pauseItem.Text = status?.Paused == true ? "Resume watching" : "Pause watching";

        var text = Describe(status);
        _statusItem.Text = status is null ? "Service is not running" : text;
        _icon.Icon = Logo.Icon(LogoFor(status));
        SetTooltip("Subtitle UTF-8 Fixer – " + (status is null ? "service is not running" : text));

        if (_main is { IsDisposed: false }) _main.ApplyStatus(status);
    }

    private void SetTooltip(string text) => _icon.Text = text.Length > 127 ? text[..127] : text;

    private async Task SendAsync(PipeCommand command)
    {
        try
        {
            var response = await PipeClient.SendAsync(new PipeRequest { Command = command });
            if (!response.Ok) MessageBox.Show(response.Error, "Subtitle UTF-8 Fixer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            ApplyStatus(response.Status ?? Status);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not reach the service: " + ex.Message, "Subtitle UTF-8 Fixer",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>Opens (or brings forward) the main window, optionally on a specific tab.</summary>
    private void ShowMain(MainPage? page)
    {
        if (_main is null || _main.IsDisposed)
        {
            _main = new MainForm(this);
            _main.Show();
        }
        else
        {
            if (_main.WindowState == FormWindowState.Minimized) _main.WindowState = FormWindowState.Normal;
            _main.Activate();
        }
        if (page is { } p) _main.ShowPage(p);
    }

    internal static void OpenFolder(string path)
    {
        if (Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    protected override void ExitThreadCore()
    {
        _timer.Stop();
        _icon.Visible = false;
        _icon.Dispose();
        _main?.Close();
        base.ExitThreadCore();
    }
}
