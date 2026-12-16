using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Service;

/// <summary>Recent results for the tray, plus log output. "Nothing to do" results are not kept.</summary>
public sealed class ActivityLog(ILogger<ActivityLog> logger)
{
    private const int Capacity = 500;
    private readonly object _gate = new();
    private readonly LinkedList<ActivityEntry> _entries = new();
    private readonly HashSet<string> _reportedProblems = new(StringComparer.OrdinalIgnoreCase);
    private long _nextId = 1;
    private DateOnly _today = DateOnly.FromDateTime(DateTime.Now);
    private int _createdToday;

    public void Record(ProcessResult r)
    {
        switch (r.Action)
        {
            case ProcessAction.NothingToDo:
                logger.LogDebug("No change: {Path} ({Reason})", r.SourcePath, r.Reason);
                return;
            case ProcessAction.Created:
                logger.LogInformation("Created {Output} [{Language}] from {Source} ({Encoding})",
                    r.OutputPath, r.Language, r.SourcePath, r.SourceEncoding);
                break;
            default:
                // Periodic rescans would report the same problem again and again: keep the first one.
                lock (_gate)
                    if (!_reportedProblems.Add($"{r.SourcePath}|{r.Action}|{r.Reason}")) return;
                logger.LogWarning("{Action}: {Path} - {Reason}", r.Action, r.SourcePath, r.Reason);
                break;
        }

        lock (_gate)
        {
            RollDay();
            if (r.Action == ProcessAction.Created) _createdToday++;
            _entries.AddLast(new ActivityEntry
            {
                Id = _nextId++,
                TimeUtc = DateTime.UtcNow,
                Action = r.Action,
                SourcePath = r.SourcePath,
                OutputPath = r.OutputPath,
                Language = r.Language,
                SourceEncoding = r.SourceEncoding,
                Reason = r.Reason,
            });
            while (_entries.Count > Capacity) _entries.RemoveFirst();
        }
    }

    public List<ActivityEntry> Since(long id)
    {
        lock (_gate) return _entries.Where(e => e.Id > id).ToList();
    }

    public (int CreatedToday, int NeedsAttention, long LastId) Counters()
    {
        lock (_gate)
        {
            RollDay();
            var attention = _entries.Count(e => e.Action is ProcessAction.Skipped or ProcessAction.Failed);
            return (_createdToday, attention, _nextId - 1);
        }
    }

    private void RollDay()
    {
        var now = DateOnly.FromDateTime(DateTime.Now);
        if (now == _today) return;
        _today = now;
        _createdToday = 0;
    }
}
