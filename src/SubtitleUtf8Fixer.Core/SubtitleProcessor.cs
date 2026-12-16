using System.Text;

namespace SubtitleUtf8Fixer.Core;

public enum ProcessAction
{
    /// <summary>A fixed UTF-8 copy with a language code was written.</summary>
    Created,
    /// <summary>Nothing needed: already UTF-8 and tagged, copy exists, or image-based subtitle.</summary>
    NothingToDo,
    /// <summary>Needs a human: encoding or language could not be determined, or the name looks wrong.</summary>
    Skipped,
    /// <summary>An error occurred (I/O, permissions...).</summary>
    Failed,
}

public sealed record ProcessResult(
    ProcessAction Action,
    string SourcePath,
    string? OutputPath = null,
    string? Language = null,
    string? SourceEncoding = null,
    string? Reason = null);

/// <summary>
/// Creates a UTF-8 copy of a subtitle file with a language code in its name.
/// The source file is only ever opened for reading, so torrents keep seeding.
/// </summary>
public static class SubtitleProcessor
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    public const string TempSuffix = ".subfix.tmp";

    private static readonly UTF8Encoding Utf8WithBom = new(true);

    /// <param name="dryRun">Decide everything but write nothing (Created means "would create").</param>
    public static ProcessResult Process(string path, bool dryRun = false)
    {
        if (!SubtitleName.IsSubtitleFile(path))
            return new(ProcessAction.NothingToDo, path, Reason: "not a subtitle file");

        string? tmp = null;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return new(ProcessAction.NothingToDo, path, Reason: "file no longer exists");
            if (info.Length == 0) return new(ProcessAction.NothingToDo, path, Reason: "empty file");
            if (info.Length > MaxFileBytes) return new(ProcessAction.Skipped, path, Reason: "file too large for a subtitle");

            byte[] raw = ReadShared(path);
            var name = SubtitleName.Parse(path);
            var detection = EncodingDetector.Detect(raw, name.TagLanguage);

            if (detection.Kind == DetectedKind.Binary)
                return new(ProcessAction.NothingToDo, path, SourceEncoding: detection.SourceEncoding, Reason: "image-based subtitle");
            if (detection.Text is null)
                return new(ProcessAction.Skipped, path, SourceEncoding: detection.SourceEncoding,
                    Reason: "could not detect the encoding" + (detection.Note is null ? "" : $" ({detection.Note})"));

            var detected = LanguageDetector.Detect(detection.Text);
            var tagged = name.TagLanguage;
            // Close relatives (Croatian/Serbian, Danish/Norwegian...) are hard to tell apart; trust the name then.
            bool siblings = tagged is not null && detected is not null && LanguageProfiles.AreSiblings(tagged, detected);

            if (detection.IsAlreadyUtf8 && tagged is not null)
            {
                if (detected is not null && !siblings)
                    return new(ProcessAction.Skipped, path, Language: detected, SourceEncoding: detection.SourceEncoding,
                        Reason: $"name says '{tagged}' but the text is '{detected}'");
                return new(ProcessAction.NothingToDo, path, Language: tagged, SourceEncoding: detection.SourceEncoding,
                    Reason: "already UTF-8 with a language code");
            }

            var language = siblings ? tagged : detected ?? tagged;
            if (language is null)
                return new(ProcessAction.Skipped, path, SourceEncoding: detection.SourceEncoding, Reason: "could not detect the language");

            var output = name.BuildOutputPath(language);
            if (File.Exists(output))
                return new(ProcessAction.NothingToDo, path, output, language, detection.SourceEncoding, "fixed copy already exists");

            if (dryRun)
                return new(ProcessAction.Created, path, output, language, detection.SourceEncoding, "dry run");

            var text = detection.Text.TrimStart('\uFEFF');
            byte[] bytes = [.. Utf8WithBom.GetPreamble(), .. Utf8WithBom.GetBytes(text)];

            tmp = Path.Combine(name.Directory, $".{Guid.NewGuid():N}{TempSuffix}");
            File.WriteAllBytes(tmp, bytes);
            try
            {
                File.Move(tmp, output, overwrite: false);
            }
            catch (IOException) when (File.Exists(output))
            {
                return new(ProcessAction.NothingToDo, path, output, language, detection.SourceEncoding, "fixed copy already exists");
            }
            tmp = null;

            var written = File.ReadAllBytes(output);
            if (!new UTF8Encoding(false, true).GetString(written, 3, written.Length - 3).Equals(text, StringComparison.Ordinal))
                return new(ProcessAction.Failed, path, output, language, detection.SourceEncoding, "verification of the written copy failed");

            File.SetLastWriteTimeUtc(output, info.LastWriteTimeUtc);
            return new(ProcessAction.Created, path, output, language, detection.SourceEncoding);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(ProcessAction.Failed, path, Reason: ex.Message);
        }
        finally
        {
            if (tmp is not null) try { File.Delete(tmp); } catch { /* best effort */ }
        }
    }

    private static byte[] ReadShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var buffer = new byte[fs.Length];
        fs.ReadExactly(buffer);
        return buffer;
    }
}
