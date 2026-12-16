using System.IO.Pipes;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Service;

/// <summary>
/// Named pipe the tray app talks to. The service runs as SYSTEM, so the pipe's ACL explicitly lets
/// signed-in (interactive) users connect.
/// </summary>
public sealed class PipeServer(
    SettingsStore settings,
    FolderWatcherService watcher,
    ProcessingQueue queue,
    ActivityLog activity,
    ILogger<PipeServer> logger) : BackgroundService
{
    private static readonly string Version =
        typeof(PipeServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "?";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var security = CreateSecurity();
        while (!stoppingToken.IsCancellationRequested)
        {
            NamedPipeServerStream pipe;
            try
            {
                pipe = NamedPipeServerStreamAcl.Create(AppPaths.PipeName, PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous, 0, 0, security);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not create the named pipe; retrying");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                continue;
            }

            try
            {
                await pipe.WaitForConnectionAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                await pipe.DisposeAsync();
                break;
            }
            _ = HandleAsync(pipe, stoppingToken);
        }
    }

    private async Task HandleAsync(NamedPipeServerStream pipe, CancellationToken ct)
    {
        await using (pipe)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                using var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
                var line = await reader.ReadLineAsync(timeout.Token);
                if (line is null) return;

                PipeResponse response;
                try
                {
                    var request = JsonSerializer.Deserialize<PipeRequest>(line, Json.Compact)
                                  ?? throw new JsonException("empty request");
                    response = Dispatch(request);
                }
                catch (JsonException ex)
                {
                    response = PipeResponse.Fail("Bad request: " + ex.Message);
                }

                var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
                await writer.WriteLineAsync(JsonSerializer.Serialize(response, Json.Compact).AsMemory(), timeout.Token);
                pipe.WaitForPipeDrain();
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException)
            {
                // client went away
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Pipe request failed");
            }
        }
    }

    private PipeResponse Dispatch(PipeRequest request)
    {
        switch (request.Command)
        {
            case PipeCommand.GetStatus:
                return new PipeResponse { Status = BuildStatus() };
            case PipeCommand.GetSettings:
                return new PipeResponse { Settings = settings.Current };
            case PipeCommand.SaveSettings:
                if (request.Settings is null) return PipeResponse.Fail("No settings given.");
                var error = settings.Update(request.Settings);
                if (error is not null) return PipeResponse.Fail(error);
                logger.LogInformation("Settings updated: {Folders}",
                    string.Join("; ", request.Settings.Folders.Select(f => $"{f.Path}{(f.Enabled ? "" : " (off)")}")));
                return new PipeResponse { Settings = settings.Current, Status = BuildStatus() };
            case PipeCommand.ScanNow:
                _ = watcher.ScanAsync(null, "requested from tray");
                return new PipeResponse { Status = BuildStatus() };
            case PipeCommand.Pause:
                watcher.Pause();
                return new PipeResponse { Status = BuildStatus() };
            case PipeCommand.Resume:
                watcher.Resume();
                return new PipeResponse { Status = BuildStatus() };
            case PipeCommand.GetActivity:
                return new PipeResponse { Activity = activity.Since(request.SinceId) };
            default:
                return PipeResponse.Fail("Unknown command.");
        }
    }

    private ServiceStatus BuildStatus()
    {
        var (created, attention, lastId) = activity.Counters();
        return new ServiceStatus
        {
            Version = Version,
            Paused = watcher.Paused,
            Scanning = watcher.Scanning,
            QueueLength = queue.Length,
            CreatedToday = created,
            NeedsAttention = attention,
            LastFullScanUtc = watcher.LastFullScanUtc,
            LastActivityId = lastId,
            Folders = watcher.FolderStatuses(),
        };
    }

    private static PipeSecurity CreateSecurity()
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null),
            PipeAccessRights.ReadWrite, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            PipeAccessRights.FullControl, AccessControlType.Allow));
        // The account running the server (SYSTEM as a service, the developer when run from a console)
        // needs full control to create further pipe instances.
        var self = WindowsIdentity.GetCurrent().User;
        if (self is not null)
            security.AddAccessRule(new PipeAccessRule(self, PipeAccessRights.FullControl, AccessControlType.Allow));
        return security;
    }
}
