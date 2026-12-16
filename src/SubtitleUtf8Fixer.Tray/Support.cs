using System.Text.Json;
using Microsoft.Win32;
using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Tray;

/// <summary>Per-user tray preferences in %AppData%\SubtitleUtf8Fixer\tray.json.</summary>
internal sealed class TrayPreferences
{
    public bool NotifyOnFix { get; set; } = true;

    private static string FilePath => Path.Combine(AppPaths.UserDir, "tray.json");

    public static TrayPreferences Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<TrayPreferences>(File.ReadAllText(FilePath), Json.Options) ?? new();
        }
        catch { /* fall back to defaults */ }
        return new();
    }

    public void Save()
    {
        Directory.CreateDirectory(AppPaths.UserDir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json.Options));
    }
}

/// <summary>The HKCU Run entry that starts the tray at sign-in.</summary>
internal static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SubtitleUtf8Fixer.Tray";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
        else key.DeleteValue(ValueName, false);
    }
}
