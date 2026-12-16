using Serilog;
using Serilog.Events;
using SubtitleUtf8Fixer.Core;
using SubtitleUtf8Fixer.Service;

// Preview mode: SubtitleUtf8Fixer.Service.exe --dry-run "E:\Some\Folder"
// Shows what the service would do with every subtitle in a folder, without writing anything.
if (args is ["--dry-run", var folder, ..])
    return DryRun.Run(folder);

Directory.CreateDirectory(AppPaths.LogDir);
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .WriteTo.Console(restrictedToMinimumLevel: LogEventLevel.Information)
    .WriteTo.File(Path.Combine(AppPaths.LogDir, "service-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        restrictedToMinimumLevel: LogEventLevel.Information)
    .CreateLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);
    builder.Services.AddWindowsService(o => o.ServiceName = AppPaths.AppName);
    builder.Services.AddSerilog();

    builder.Services.AddSingleton<SettingsStore>();
    builder.Services.AddSingleton<ActivityLog>();
    builder.Services.AddSingleton<ProcessingQueue>();
    builder.Services.AddHostedService(sp => sp.GetRequiredService<ProcessingQueue>());
    builder.Services.AddSingleton<FolderWatcherService>();
    builder.Services.AddHostedService(sp => sp.GetRequiredService<FolderWatcherService>());
    builder.Services.AddHostedService<PipeServer>();

    Log.Information("SubtitleUtf8Fixer service starting");
    await builder.Build().RunAsync();
    return 0;
}
catch (Exception ex)
{
    Log.Fatal(ex, "Service terminated unexpectedly");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}
