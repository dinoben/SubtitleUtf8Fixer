using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace SubtitleUtf8Fixer.Core;

public enum PipeCommand { GetStatus, GetSettings, SaveSettings, ScanNow, Pause, Resume, GetActivity }

public sealed class PipeRequest
{
    public PipeCommand Command { get; set; }
    public ServiceSettings? Settings { get; set; }
    public long SinceId { get; set; }
}

public sealed class PipeResponse
{
    public bool Ok { get; set; } = true;
    public string? Error { get; set; }
    public ServiceStatus? Status { get; set; }
    public ServiceSettings? Settings { get; set; }
    public List<ActivityEntry>? Activity { get; set; }

    public static PipeResponse Fail(string error) => new() { Ok = false, Error = error };
}

public sealed class FolderStatus
{
    public string Path { get; set; } = "";
    public bool Enabled { get; set; }
    public bool Exists { get; set; }
    public bool Watching { get; set; }
}

public sealed class ServiceStatus
{
    public string Version { get; set; } = "";
    public bool Paused { get; set; }
    public bool Scanning { get; set; }
    public int QueueLength { get; set; }
    public int CreatedToday { get; set; }
    public int NeedsAttention { get; set; }
    public DateTime? LastFullScanUtc { get; set; }
    public long LastActivityId { get; set; }
    public List<FolderStatus> Folders { get; set; } = [];
}

public sealed class ActivityEntry
{
    public long Id { get; set; }
    public DateTime TimeUtc { get; set; }
    public ProcessAction Action { get; set; }
    public string SourcePath { get; set; } = "";
    public string? OutputPath { get; set; }
    public string? Language { get; set; }
    public string? SourceEncoding { get; set; }
    public string? Reason { get; set; }
}

/// <summary>Tray side of the named pipe: one request/response per connection, one JSON object per line.</summary>
public static class PipeClient
{
    public static async Task<PipeResponse> SendAsync(PipeRequest request, int timeoutMs = 2000, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs * 3);
        await using var pipe = new NamedPipeClientStream(".", AppPaths.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(timeoutMs, cts.Token);

        var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
        await writer.WriteLineAsync(JsonSerializer.Serialize(request, Json.Compact).AsMemory(), cts.Token);

        using var reader = new StreamReader(pipe, Encoding.UTF8);
        var line = await reader.ReadLineAsync(cts.Token) ?? throw new IOException("The service closed the connection.");
        return JsonSerializer.Deserialize<PipeResponse>(line, Json.Compact) ?? PipeResponse.Fail("Empty response");
    }
}
