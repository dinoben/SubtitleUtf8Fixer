using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Service;

/// <summary>
/// Watches the configured folders (recursively), scans them fully on start, when a folder is added,
/// periodically, and on request, and feeds every subtitle file into the <see cref="ProcessingQueue"/>.
/// </summary>
public sealed class FolderWatcherService : BackgroundService
{
    private static readonly TimeSpan HousekeepingInterval = TimeSpan.FromMinutes(1);

    private readonly SettingsStore _settings;
    private readonly ProcessingQueue _queue;
    private readonly ILogger<FolderWatcherService> _logger;
    private readonly object _gate = new();
    private readonly Dictionary<string, FileSystemWatcher> _watchers = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _scanLock = new(1, 1);
    private volatile bool _paused;
    private int _scanning;
    private CancellationToken _stopping;

    public FolderWatcherService(SettingsStore settings, ProcessingQueue queue, ILogger<FolderWatcherService> logger)
    {
        _settings = settings;
        _queue = queue;
        _logger = logger;
        _settings.Changed += OnSettingsChanged;
    }

    public bool Paused => _paused;
    public bool Scanning => Volatile.Read(ref _scanning) > 0 || _queue.IsBusy;
    public DateTime? LastFullScanUtc { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stopping = stoppingToken;
        _logger.LogInformation("Data folder: {Dir}", AppPaths.DataDir);
        SyncWatchers();
        _ = ScanAsync(null, "startup");

        var lastPeriodic = DateTime.UtcNow;
        using var timer = new PeriodicTimer(HousekeepingInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            // Folders that were missing (drive not ready, renamed...) get picked up when they appear.
            var added = SyncWatchers();
            foreach (var folder in added) _ = ScanAsync([folder], "folder became available");

            var hours = _settings.Current.PeriodicRescanHours;
            if (hours > 0 && DateTime.UtcNow - lastPeriodic >= TimeSpan.FromHours(hours))
            {
                lastPeriodic = DateTime.UtcNow;
                _ = ScanAsync(null, "periodic rescan");
            }
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            foreach (var w in _watchers.Values) w.Dispose();
            _watchers.Clear();
        }
        return base.StopAsync(cancellationToken);
    }

    public void Pause()
    {
        _paused = true;
        _logger.LogInformation("Watching paused");
    }

    public void Resume()
    {
        if (!_paused) return;
        _paused = false;
        _logger.LogInformation("Watching resumed");
        _ = ScanAsync(null, "resume");
    }

    public List<FolderStatus> FolderStatuses()
    {
        lock (_gate)
            return _settings.Current.Folders.Select(f => new FolderStatus
            {
                Path = f.Path,
                Enabled = f.Enabled,
                Exists = Directory.Exists(f.Path),
                Watching = _watchers.ContainsKey(f.Path),
            }).ToList();
    }

    /// <summary>Full scan of the given folders (all enabled folders when null).</summary>
    public async Task ScanAsync(IReadOnlyList<string>? folders, string reason)
    {
        if (_paused) return;
        Interlocked.Increment(ref _scanning);
        try
        {
            await _scanLock.WaitAsync(_stopping);
            try
            {
                var targets = folders ?? _settings.Current.Folders.Where(f => f.Enabled).Select(f => f.Path).ToList();
                _logger.LogInformation("Scanning {Count} folder(s): {Reason}", targets.Count, reason);
                int found = 0;
                await Task.Run(() =>
                {
                    foreach (var root in targets.Where(Directory.Exists))
                        foreach (var file in EnumerateSubtitles(root))
                        {
                            if (_stopping.IsCancellationRequested || _paused) return;
                            _queue.Enqueue(file);
                            found++;
                        }
                }, _stopping);
                if (folders is null) LastFullScanUtc = DateTime.UtcNow;
                _logger.LogInformation("Scan queued {Found} subtitle file(s)", found);
            }
            finally { _scanLock.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _logger.LogError(ex, "Scan failed"); }
        finally { Interlocked.Decrement(ref _scanning); }
    }

    private static IEnumerable<string> EnumerateSubtitles(string root) =>
        Directory.EnumerateFiles(root, "*", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.System,
        }).Where(SubtitleName.IsSubtitleFile);

    /// <summary>Creates/removes watchers to match settings. Returns folders that just started being watched.</summary>
    private List<string> SyncWatchers()
    {
        var added = new List<string>();
        var wanted = _settings.Current.Folders.Where(f => f.Enabled).Select(f => f.Path)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        lock (_gate)
        {
            foreach (var path in _watchers.Keys.Where(p => !wanted.Contains(p) || !Directory.Exists(p)).ToList())
            {
                _watchers[path].Dispose();
                _watchers.Remove(path);
                _logger.LogInformation("Stopped watching {Path}", path);
            }
            foreach (var path in wanted.Where(p => !_watchers.ContainsKey(p)))
            {
                if (!Directory.Exists(path)) continue;
                try
                {
                    _watchers[path] = CreateWatcher(path);
                    added.Add(path);
                    _logger.LogInformation("Watching {Path}", path);
                }
                catch (Exception ex) { _logger.LogError(ex, "Could not watch {Path}", path); }
            }
        }
        return added;
    }

    private FileSystemWatcher CreateWatcher(string path)
    {
        var w = new FileSystemWatcher(path)
        {
            IncludeSubdirectories = true,
            InternalBufferSize = 64 * 1024,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };
        w.Created += (_, e) => OnPath(e.FullPath);
        w.Changed += (_, e) => OnPath(e.FullPath);
        w.Renamed += (_, e) => OnPath(e.FullPath);
        w.Error += (_, e) => OnWatcherError(path, e.GetException());
        w.EnableRaisingEvents = true;
        return w;
    }

    private void OnPath(string fullPath)
    {
        if (_paused) return;
        try
        {
            if (SubtitleName.IsSubtitleFile(fullPath))
            {
                _queue.Enqueue(fullPath);
            }
            else if (Directory.Exists(fullPath))
            {
                // A whole folder moved in (e.g. torrent client moving a finished download):
                // Windows reports only the folder, so look inside it.
                foreach (var file in EnumerateSubtitles(fullPath)) _queue.Enqueue(file);
            }
        }
        catch (Exception ex) { _logger.LogWarning(ex, "Could not handle change for {Path}", fullPath); }
    }

    private void OnWatcherError(string root, Exception ex)
    {
        _logger.LogWarning(ex, "Watcher error on {Path}; rescanning it", root);
        lock (_gate)
        {
            if (_watchers.Remove(root, out var dead)) dead.Dispose();
        }
        SyncWatchers();
        _ = ScanAsync([root], "watcher error");
    }

    private void OnSettingsChanged(ServiceSettings old, ServiceSettings updated)
    {
        var before = old.Folders.Where(f => f.Enabled).Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        SyncWatchers();
        var newlyEnabled = updated.Folders.Where(f => f.Enabled && !before.Contains(f.Path)).Select(f => f.Path).ToList();
        if (newlyEnabled.Count > 0) _ = ScanAsync(newlyEnabled, "folder added");
    }
}
