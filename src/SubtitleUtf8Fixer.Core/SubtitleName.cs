using System.Text.RegularExpressions;

namespace SubtitleUtf8Fixer.Core;

/// <summary>A parsed subtitle file name and the language tag it already carries, if any.</summary>
/// <param name="TagLanguage">Normalised ISO 639-1 code found in the name, or null.</param>
/// <param name="TagSegmentIndex">Index of the tag among the stem's dot-separated segments,
/// or -1 when the tag is glued with another separator (e.g. <c>Cube_Eng</c>, <c>English(SDH)</c>).</param>
public sealed partial record SubtitleName(string Directory, string Stem, string Extension, string? TagLanguage, int TagSegmentIndex)
{
    public static readonly IReadOnlySet<string> SubtitleExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".srt", ".ass", ".ssa", ".vtt", ".sub", ".smi", ".sami" };

    public static bool IsSubtitleFile(string path) => SubtitleExtensions.Contains(Path.GetExtension(path));

    public static SubtitleName Parse(string path)
    {
        var dir = Path.GetDirectoryName(path) ?? "";
        var ext = Path.GetExtension(path);
        var stem = Path.GetFileNameWithoutExtension(path);

        // 1) Standard convention: a dot-separated segment near the end (Movie.he.srt, Movie.Heb.forced.srt)
        var segments = stem.Split('.');
        for (int i = segments.Length - 1; i > 0; i--)
        {
            if (LanguageTags.IsModifier(segments[i])) continue;
            if (LanguageTags.TryNormalize(segments[i], allowTwoLetter: true, out var lang))
                return new(dir, stem, ext, lang, i);
            // Language with a region or script: pt-BR, zh-TW, en_US, es-419, zh-Hant
            var regional = RegionalTag().Match(segments[i]);
            if (regional.Success && LanguageTags.TryNormalize(regional.Groups[1].Value, allowTwoLetter: true, out lang))
                return new(dir, stem, ext, lang, i);
            break;
        }

        // 2) Other separators or the whole name (English.srt, 2_English.srt, Cube_Eng.srt, English(SDH).srt)
        var tokens = TokenSplitter().Split(stem).Where(t => t.Length > 0).ToArray();
        for (int i = tokens.Length - 1; i >= 0; i--)
        {
            if (LanguageTags.IsModifier(tokens[i])) continue;
            if (LanguageTags.TryNormalize(tokens[i], allowTwoLetter: tokens.Length == 1, out var lang))
                return new(dir, stem, ext, lang, -1);
            break;
        }
        return new(dir, stem, ext, null, -1);
    }

    /// <summary>Full path for the fixed UTF-8 copy. Never equal to the source path.</summary>
    public string BuildOutputPath(string language)
    {
        string newStem;
        if (TagSegmentIndex >= 0)
        {
            var segments = Stem.Split('.').ToList();
            segments[TagSegmentIndex] = language;
            newStem = string.Join('.', segments);
            if (string.Equals(newStem, Stem, StringComparison.OrdinalIgnoreCase))
            {
                segments.Insert(TagSegmentIndex, "utf8");
                newStem = string.Join('.', segments);
            }
        }
        else
        {
            newStem = $"{Stem}.{language}";
        }
        return Path.Combine(Directory, newStem + Extension);
    }

    [GeneratedRegex(@"[.\s_\-\[\]()]+")]
    private static partial Regex TokenSplitter();

    [GeneratedRegex(@"^([A-Za-z]{2,3})[-_](?:[A-Za-z]{2}|\d{3}|Hans|Hant)$")]
    private static partial Regex RegionalTag();
}

public static class LanguageTags
{
    private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> TwoLetter = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Modifiers = new(StringComparer.OrdinalIgnoreCase)
        { "sdh", "forced", "hi", "cc", "utf8", "utf-8", "full", "default" };

    static LanguageTags()
    {
        // code, aliases (3-letter codes, common release-group codes and English names).
        // Some two-letter codes are only accepted spelled out, because as a last name segment they are
        // usually something else: "Just.Do.It", "Let.It.Be", "Rocky.VI", "Movie.UK", "Hi", "ID", "Ms".
        Add("he", true, "heb", "iw", "hebrew");
        Add("en", true, "eng", "english");
        Add("ru", true, "rus", "russian");
        Add("uk", false, "ukr", "ukrainian");
        Add("bg", true, "bul", "bulgarian");
        Add("sr", true, "srp", "scc", "serbian");
        Add("mk", true, "mac", "mkd", "macedonian");
        Add("be", false, "bel", "belarusian");
        Add("ar", true, "ara", "arabic");
        Add("fa", true, "per", "fas", "persian", "farsi");
        Add("ur", true, "urd", "urdu");
        Add("fr", true, "fre", "fra", "french");
        Add("es", true, "spa", "spanish", "esp");
        Add("pt", true, "por", "portuguese", "pob", "pb", "brazilian");
        Add("it", false, "ita", "italian");
        Add("de", true, "ger", "deu", "german");
        Add("nl", true, "dut", "nld", "dutch");
        Add("sv", true, "swe", "swedish");
        Add("da", true, "dan", "danish");
        Add("no", false, "nor", "nob", "nno", "norwegian");
        Add("fi", true, "fin", "finnish");
        Add("et", false, "est", "estonian");
        Add("lv", true, "lav", "latvian");
        Add("lt", true, "lit", "lithuanian");
        Add("pl", true, "pol", "polish");
        Add("cs", true, "cze", "ces", "czech");
        Add("sk", true, "slo", "slk", "slovak");
        Add("sl", true, "slv", "slovenian", "slovene");
        Add("hu", true, "hun", "hungarian");
        Add("ro", true, "rum", "ron", "romanian");
        Add("hr", true, "hrv", "scr", "croatian");
        Add("bs", true, "bos", "bosnian");
        Add("tr", true, "tur", "turkish");
        Add("el", true, "gre", "ell", "greek");
        Add("th", true, "tha", "thai");
        Add("hi", false, "hin", "hindi");
        Add("vi", false, "vie", "vietnamese");
        Add("id", false, "ind", "indonesian");
        Add("ms", false, "may", "msa", "malay");
        Add("zh", true, "chi", "zho", "chs", "cht", "chinese");
        Add("ja", true, "jpn", "japanese");
        Add("ko", true, "kor", "korean");
        TwoLetter.Add("iw");
        TwoLetter.Add("pb");
    }

    private static void Add(string code, bool twoLetterAllowed, params string[] aliases)
    {
        Map[code] = code;
        if (twoLetterAllowed) TwoLetter.Add(code);
        foreach (var a in aliases) Map[a] = code;
    }

    public static bool IsModifier(string token) => Modifiers.Contains(token);

    public static bool TryNormalize(string token, bool allowTwoLetter, out string code)
    {
        code = "";
        if (!Map.TryGetValue(token, out var c)) return false;
        if (token.Length == 2 && (!allowTwoLetter || !TwoLetter.Contains(token))) return false;
        code = c;
        return true;
    }
}
