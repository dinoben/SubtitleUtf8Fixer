using System.Drawing.Imaging;
using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Tray;

/// <summary>
/// Developer aid: <c>SubtitleUtf8Fixer.Tray.exe --screenshot DIR</c> renders every tab of the main window
/// off-screen (live data from the service) at normal and minimum size, to check layout without clicking around.
/// </summary>
internal static class Screenshots
{
    private sealed class ReadOnlyHost : ITrayHost
    {
        public ServiceStatus? Status { get; set; }
        public bool NotifyOnFix { get; set; } = true;
        public bool StartWithWindows { get; set; } = true;
        public Task ScanNowAsync() => Task.CompletedTask;
        public Task TogglePauseAsync() => Task.CompletedTask;
        public Task RefreshAsync() => Task.CompletedTask;
        public void ExitTray() { }
    }

    /// <param name="demo">Use made-up folders and files instead of the service (for README screenshots).</param>
    public static void Run(string dir, bool demo = false)
    {
        Directory.CreateDirectory(dir);
        var host = new ReadOnlyHost();
        if (demo)
        {
            Environment.SetEnvironmentVariable("SUBTITLEFIXER_PIPE", "SubtitleUtf8Fixer-demo-" + Guid.NewGuid().ToString("N"));
            host.Status = Demo.Status;
        }
        else
        {
            try { host.Status = PipeClient.SendAsync(new PipeRequest { Command = PipeCommand.GetStatus }).GetAwaiter().GetResult().Status; }
            catch { /* render the "service not running" state */ }
        }

        using var form = new MainForm(host)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-5000, -5000),
            ShowInTaskbar = false,
        };
        form.Show();
        Pump(3000);
        if (demo)
        {
            form.Folders.Display(Demo.Settings, Demo.Status);
            form.Activity.Add(Demo.Activity);
            Pump(300);
        }

        foreach (var (size, suffix) in new[] { (form.Size, ""), (form.MinimumSize, "-min") })
        {
            form.Size = size;
            Pump(300);
            foreach (var page in Enum.GetValues<MainPage>())
            {
                form.ShowPage(page);
                Pump(400);
                using var bmp = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(bmp, new Rectangle(Point.Empty, form.Size));
                bmp.Save(Path.Combine(dir, $"main-{page.ToString().ToLowerInvariant()}{suffix}.png"), ImageFormat.Png);
            }
        }
        // Exercise the folder list like a user: untick a folder, check Save lights up, tick it back.
        var report = new List<string>();
        form.Size = new Size(1040, 600);
        form.ShowPage(MainPage.Folders);
        Pump(400);
        var list = Find<ListView>(form.Folders).First();
        var save = Find<Button>(form.Folders).First(b => b.Text == "Save changes");
        report.Add($"start:    rows={list.Items.Count} unsaved={form.Folders.HasUnsavedChanges} saveEnabled={save.Enabled}");
        if (list.Items.Count > 0)
        {
            list.Items[0].Checked = !list.Items[0].Checked;
            Pump(300);
            report.Add($"toggled:  unsaved={form.Folders.HasUnsavedChanges} saveEnabled={save.Enabled}");
            using (var bmp = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bmp, new Rectangle(Point.Empty, form.Size));
                bmp.Save(Path.Combine(dir, "main-folders-edited.png"), ImageFormat.Png);
            }
            list.Items[0].Checked = !list.Items[0].Checked;
            Pump(300);
            report.Add($"reverted: unsaved={form.Folders.HasUnsavedChanges} saveEnabled={save.Enabled}");
        }
        File.WriteAllLines(Path.Combine(dir, "report.txt"), report);
        form.Close();
    }

    private static IEnumerable<T> Find<T>(Control root) where T : Control =>
        root.Controls.Cast<Control>().SelectMany(c => (c is T t ? [t] : Enumerable.Empty<T>()).Concat(Find<T>(c)));

    private static void Pump(int ms)
    {
        var until = DateTime.UtcNow.AddMilliseconds(ms);
        while (DateTime.UtcNow < until)
        {
            Application.DoEvents();
            Thread.Sleep(20);
        }
    }
}

/// <summary>Made-up folders and files for README screenshots.</summary>
internal static class Demo
{
    public static readonly ServiceSettings Settings = new()
    {
        Folders =
        [
            new() { Path = @"D:\Movies" },
            new() { Path = @"D:\TV Shows" },
            new() { Path = @"D:\Downloads\Completed" },
        ],
    };

    public static readonly ServiceStatus Status = new()
    {
        Version = "1.0.0",
        CreatedToday = 9,
        NeedsAttention = 0,
        LastActivityId = 10,
        Folders = Settings.Folders.Select(f => new FolderStatus { Path = f.Path, Enabled = true, Exists = true, Watching = true }).ToList(),
    };

    public static readonly List<ActivityEntry> Activity = Entries(
        ("Night.Harbor.2024.1080p.WEB-DL", @"D:\Movies\Night Harbor (2024)", "he", "windows-1255"),
        ("Night.Harbor.2024.1080p.WEB-DL", @"D:\Movies\Night Harbor (2024)", "ar", "windows-1256"),
        ("The.Long.Field.2023.720p.BluRay", @"D:\Movies\The Long Field (2023)", "pl", "windows-1250"),
        ("The.Long.Field.2023.720p.BluRay", @"D:\Movies\The Long Field (2023)", "ru", "windows-1251"),
        ("Paper.Lanterns.S01E03.1080p", @"D:\TV Shows\Paper Lanterns\Season 1", "el", "windows-1253"),
        ("Paper.Lanterns.S01E03.1080p", @"D:\TV Shows\Paper Lanterns\Season 1", "fr", "utf-8 (double-encoded)"),
        ("Paper.Lanterns.S01E04.1080p", @"D:\TV Shows\Paper Lanterns\Season 1", "zh", "gbk"),
        ("Quiet.Engines.2022.1080p.WEB", @"D:\Downloads\Completed\Quiet Engines (2022)", "tr", "windows-1254"),
        ("Quiet.Engines.2022.1080p.WEB", @"D:\Downloads\Completed\Quiet Engines (2022)", "es", "utf-8"));

    private static List<ActivityEntry> Entries(params (string Name, string Dir, string Lang, string Enc)[] items)
    {
        var start = DateTime.UtcNow.AddMinutes(-items.Length * 3);
        var list = items.Select((x, i) => new ActivityEntry
        {
            Id = i + 1,
            TimeUtc = start.AddMinutes(i * 3),
            Action = ProcessAction.Created,
            SourcePath = Path.Combine(x.Dir, x.Name + ".srt"),
            OutputPath = Path.Combine(x.Dir, $"{x.Name}.{x.Lang}.srt"),
            Language = x.Lang,
            SourceEncoding = x.Enc,
        }).ToList();
        list.Add(new ActivityEntry
        {
            Id = list.Count + 1,
            TimeUtc = DateTime.UtcNow,
            Action = ProcessAction.Skipped,
            SourcePath = @"D:\Downloads\Completed\Quiet Engines (2022)\extras.srt",
            SourceEncoding = "windows-1252",
            Reason = "could not detect the language",
        });
        return list;
    }
}
