using System.Text.Json;
using System.Text.Json.Serialization;

namespace SubtitleUtf8Fixer.Core;

public sealed class WatchedFolder
{
    public string Path { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class ServiceSettings
{
    public List<WatchedFolder> Folders { get; set; } = [];

    /// <summary>A file is processed once its size and timestamp are unchanged for this long.</summary>
    public int StabilitySeconds { get; set; } = 5;

    /// <summary>Safety-net full rescan interval, in case a watcher event was missed. 0 disables it.</summary>
    public int PeriodicRescanHours { get; set; } = 6;

    /// <summary>No folders: they are chosen in the tray app, or passed to install.ps1 -Folders.</summary>
    public static ServiceSettings CreateDefault() => new();

    public static ServiceSettings LoadOrCreate(string file)
    {
        if (File.Exists(file))
        {
            var loaded = JsonSerializer.Deserialize<ServiceSettings>(File.ReadAllText(file), Json.Options);
            if (loaded is not null) return loaded;
        }
        var settings = CreateDefault();
        settings.Save(file);
        return settings;
    }

    public void Save(string file)
    {
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        var tmp = file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json.Options));
        File.Move(tmp, file, overwrite: true);
    }

    public ServiceSettings Clone() =>
        JsonSerializer.Deserialize<ServiceSettings>(JsonSerializer.Serialize(this, Json.Options), Json.Options)!;
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Single-line variant for the pipe protocol (one message per line).</summary>
    public static readonly JsonSerializerOptions Compact = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}

public static class AppPaths
{
    public const string AppName = "SubtitleUtf8Fixer";

    /// <summary>C:\ProgramData\SubtitleUtf8Fixer, or SUBTITLEFIXER_DATA_DIR when set (for testing).</summary>
    public static string DataDir =>
        Environment.GetEnvironmentVariable("SUBTITLEFIXER_DATA_DIR") is { Length: > 0 } custom
            ? custom
            : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AppName);

    public static string SettingsFile => System.IO.Path.Combine(DataDir, "settings.json");
    public static string LogDir => System.IO.Path.Combine(DataDir, "logs");

    /// <summary>Per-user tray preferences: %AppData%\SubtitleUtf8Fixer.</summary>
    public static string UserDir =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName);

    public static string PipeName =>
        Environment.GetEnvironmentVariable("SUBTITLEFIXER_PIPE") is { Length: > 0 } custom ? custom : AppName;
}
