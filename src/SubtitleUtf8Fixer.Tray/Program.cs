using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Tray;

static class Program
{
    private static DateTime _lastErrorShown = DateTime.MinValue;

    public static string ErrorLog => Path.Combine(AppPaths.UserDir, "tray-errors.log");

    [STAThread]
    static void Main(string[] args)
    {
        // Regenerates app.ico and preview images from the logo drawing code.
        if (args is ["--export-icon", var dir, ..])
        {
            Logo.Export(dir);
            return;
        }
        // Renders the main window's tabs to PNGs for layout checks (reads from the service, changes nothing).
        // Errors are not caught here, so a bug ends the run with a non-zero exit code instead of a dialog.
        // Add --demo to use made-up data instead of the service (for the README).
        if (args is ["--screenshot", var shots, ..])
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            ApplicationConfiguration.Initialize();
            Screenshots.Run(shots, demo: args.Contains("--demo"));
            return;
        }

        // One tray icon per user session.
        using var single = new Mutex(true, @"Local\SubtitleUtf8Fixer.Tray", out bool isFirst);
        if (!isFirst) return;

        // A bug in a window must not take the tray icon down: log it and carry on.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportError(e.Exception);

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayContext());
    }

    private static void ReportError(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.UserDir);
            File.AppendAllText(ErrorLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { /* nothing more we can do */ }

        // Tell the user once in a while, not on every repeat of the same problem.
        if (DateTime.UtcNow - _lastErrorShown < TimeSpan.FromMinutes(1)) return;
        _lastErrorShown = DateTime.UtcNow;
        MessageBox.Show(
            $"Something went wrong in the Subtitle UTF-8 Fixer window:\n\n{ex.Message}\n\n" +
            $"The tray keeps running and the service is not affected. Details were saved to:\n{ErrorLog}",
            "Subtitle UTF-8 Fixer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
