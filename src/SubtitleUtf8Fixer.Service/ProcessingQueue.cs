using System.Collections.Concurrent;
using System.Threading.Channels;
using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Service;

/// <summary>
/// De-duplicated queue of subtitle paths. Each file is processed only once it is complete:
/// nobody is writing to it and its size/timestamp stopped changing.
/// </summary>
public sealed class ProcessingQueue(SettingsStore settings, ActivityLog activity, ILogger<ProcessingQueue> logger) : BackgroundService
{
    private const int MaxParallel = 4;
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(10);

    private readonly Channel<string> _channel = Channel.CreateUnbounded<string>();
    private readonly ConcurrentDictionary<string, byte> _pending = new(StringComparer.OrdinalIgnoreCase);
    private int _inFlight;

    public int Length => _pending.Count;

    public void Enqueue(string path)
    {
        if (!SubtitleName.IsSubtitleFile(path)) return;
        if (_pending.TryAdd(path, 0)) _channel.Writer.TryWrite(path);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var gate = new SemaphoreSlim(MaxParallel);
        await foreach (var path in _channel.Reader.ReadAllAsync(stoppingToken))
        {
            await gate.WaitAsync(stoppingToken);
            Interlocked.Increment(ref _inFlight);
            _ = Task.Run(async () =>
            {
                try { await HandleAsync(path, stoppingToken); }
                catch (OperationCanceledException) { }
                catch (Exception ex) { logger.LogError(ex, "Unexpected error processing {Path}", path); }
                finally
                {
                    _pending.TryRemove(path, out _);
                    Interlocked.Decrement(ref _inFlight);
                    gate.Release();
                }
            }, CancellationToken.None);
        }
    }

    private async Task HandleAsync(string path, CancellationToken ct)
    {
        if (!await WaitUntilCompleteAsync(path, ct)) return;
        activity.Record(SubtitleProcessor.Process(path));
    }

    private async Task<bool> WaitUntilCompleteAsync(string path, CancellationToken ct)
    {
        var quiet = TimeSpan.FromSeconds(settings.Current.StabilitySeconds);
        var started = DateTime.UtcNow;
        (long, DateTime)? previous = null;
        int unchangedLooks = 0;

        while (true)
        {
            var info = new FileInfo(path);
            if (!info.Exists) return false;

            var snapshot = (info.Length, info.LastWriteTimeUtc);
            bool untouchedLongEnough = DateTime.UtcNow - info.LastWriteTimeUtc >= quiet;
            unchangedLooks = previous == snapshot ? unchangedLooks + 1 : 0;
            if ((untouchedLongEnough || unchangedLooks > 0) && NobodyIsWriting(path)) return true;
            // A seeding torrent client may hold the file open for writing forever; if it has been
            // idle for several checks, it is complete (we read with FileShare.ReadWrite anyway).
            if (unchangedLooks >= 3 && untouchedLongEnough) return true;

            if (DateTime.UtcNow - started > GiveUpAfter)
            {
                activity.Record(new ProcessResult(ProcessAction.Failed, path,
                    Reason: "file kept changing or stayed locked for 10 minutes; will retry on the next scan"));
                return false;
            }
            previous = snapshot;
            await Task.Delay(quiet, ct);
        }
    }

    /// <summary>Succeeds only if no other process has the file open for writing.</summary>
    private static bool NobodyIsWriting(string path)
    {
        try
        {
            using var _ = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public bool IsBusy => !_pending.IsEmpty || Volatile.Read(ref _inFlight) > 0;
}
