using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Service;

/// <summary>Holds the live settings and persists them to ProgramData.</summary>
public sealed class SettingsStore
{
    private readonly object _gate = new();
    private ServiceSettings _current;

    public SettingsStore() => _current = ServiceSettings.LoadOrCreate(AppPaths.SettingsFile);

    public event Action<ServiceSettings, ServiceSettings>? Changed;

    public ServiceSettings Current
    {
        get { lock (_gate) return _current.Clone(); }
    }

    /// <summary>Validates and saves new settings. Returns an error message or null.</summary>
    public string? Update(ServiceSettings updated)
    {
        ServiceSettings old;
        lock (_gate)
        {
            var known = new HashSet<string>(_current.Folders.Select(f => Normalize(f.Path)), StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var folder in updated.Folders)
            {
                if (string.IsNullOrWhiteSpace(folder.Path)) return "A folder path is empty.";
                if (!Path.IsPathFullyQualified(folder.Path)) return $"Not a full path: {folder.Path}";
                folder.Path = Normalize(folder.Path);
                if (!seen.Add(folder.Path)) return $"Folder listed twice: {folder.Path}";
                if (!known.Contains(folder.Path) && !Directory.Exists(folder.Path)) return $"Folder not found: {folder.Path}";
            }
            if (updated.StabilitySeconds is < 1 or > 600) return "StabilitySeconds must be between 1 and 600.";
            if (updated.PeriodicRescanHours is < 0 or > 168) return "PeriodicRescanHours must be between 0 and 168.";

            old = _current;
            _current = updated.Clone();
            _current.Save(AppPaths.SettingsFile);
        }
        Changed?.Invoke(old.Clone(), updated.Clone());
        return null;
    }

    public static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
