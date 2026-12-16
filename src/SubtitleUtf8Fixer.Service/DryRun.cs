using System.Text;
using SubtitleUtf8Fixer.Core;

namespace SubtitleUtf8Fixer.Service;

/// <summary>Prints what would happen to every subtitle in a folder. Writes nothing.</summary>
internal static class DryRun
{
    public static int Run(string folder)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (!Directory.Exists(folder))
        {
            Console.Error.WriteLine($"Folder not found: {folder}");
            return 2;
        }

        var counts = new Dictionary<ProcessAction, int>();
        var files = Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
            .Where(SubtitleName.IsSubtitleFile);
        foreach (var file in files)
        {
            var r = SubtitleProcessor.Process(file, dryRun: true);
            counts[r.Action] = counts.GetValueOrDefault(r.Action) + 1;
            var rel = Path.GetRelativePath(folder, file);
            var line = r.Action switch
            {
                ProcessAction.Created => $"CREATE   [{r.Language}] {r.SourceEncoding,-14} {rel}  ->  {Path.GetFileName(r.OutputPath)}",
                ProcessAction.NothingToDo => $"OK                              {rel}  ({r.Reason})",
                _ => $"{r.Action.ToString().ToUpperInvariant(),-8} {r.SourceEncoding,-20}    {rel}  ({r.Reason})",
            };
            Console.WriteLine(line);
        }
        Console.WriteLine();
        Console.WriteLine(string.Join(", ", counts.Select(kv => $"{kv.Key}: {kv.Value}")));
        return 0;
    }
}
