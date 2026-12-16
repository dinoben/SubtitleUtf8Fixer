using System.Text.RegularExpressions;

namespace SubtitleUtf8Fixer.Core;

/// <param name="Code">ISO 639-1 code.</param>
/// <param name="Evidence">How strongly the text supports it: matched common words for scored languages,
/// letter count for languages recognised by script alone. 0 means "a letter-based fallback guess".</param>
/// <param name="Share">Evidence as a share of the words in the text (0 when not word-based).</param>
public sealed record LanguageGuess(string Code, Script Script, int Evidence, double Share = 0);

/// <summary>
/// Detects the language of subtitle text. First the writing system (Hebrew, Arabic, Cyrillic, Greek, Thai,
/// Devanagari, Hangul, Japanese, Chinese, Latin), then — where a script is shared by several languages —
/// the language whose common words appear most. Returns null when the text doesn't say clearly.
/// </summary>
public static partial class LanguageDetector
{
    public static string? Detect(string text) => Guess(text)?.Code;

    public static LanguageGuess? Guess(string text)
    {
        var s = ScriptCounts.Of(text);
        (Script Script, int Count)[] scripts =
        [
            (Script.Hebrew, s.Hebrew), (Script.Arabic, s.Arabic), (Script.Cyrillic, s.Cyrillic), (Script.Greek, s.Greek),
            (Script.Thai, s.Thai), (Script.Devanagari, s.Devanagari), (Script.Hangul, s.Hangul), (Script.Chinese, s.Han + s.Kana),
        ];
        var (top, count) = scripts.MaxBy(x => x.Count);
        int minimum = top is Script.Thai or Script.Hangul or Script.Chinese ? 20 : 50;

        if (count >= minimum && count > s.Latin * 0.3)
        {
            return top switch
            {
                Script.Hebrew => ByWords(text, Script.Hebrew) ?? new("he", Script.Hebrew, 0),
                Script.Thai => ThaiByWords(text, count),
                Script.Devanagari => new("hi", Script.Devanagari, count),
                Script.Hangul => new("ko", Script.Hangul, count),
                Script.Chinese => s.Kana >= 0.05 * count ? new("ja", Script.Japanese, count) : new("zh", Script.Chinese, count),
                Script.Greek => ByWords(text, Script.Greek) ?? new("el", Script.Greek, 0),
                Script.Cyrillic => ByWords(text, Script.Cyrillic) ?? CyrillicByLetters(text, s.Cyrillic),
                Script.Arabic => ByWords(text, Script.Arabic) ?? ArabicByLetters(text),
                _ => null,
            };
        }
        return s.Latin >= 50 ? ByWords(text, Script.Latin) : null;
    }

    /// <summary>Scores the text against every language of the script by common-word hits.</summary>
    private static LanguageGuess? ByWords(string text, Script script)
    {
        var tokens = Tokens(text, script);
        if (tokens.Count < 10) return null;

        var scores = LanguageProfiles.All
            .Where(p => p.Script == script)
            .Select(p => (p.Code, Hits: tokens.Count(p.Words.Contains)))
            .OrderByDescending(x => x.Hits)
            .ToList();
        var best = scores[0];
        int second = scores.Count > 1 ? scores[1].Hits : 0;
        int n = tokens.Count;

        double share = (double)best.Hits / n;
        bool confident = script == Script.Latin
            ? best.Hits >= 8 && share >= 0.06 && best.Hits - second >= Math.Max(3, 0.02 * n)
            : best.Hits >= 5 && share >= 0.05 && best.Hits - second >= Math.Max(2, 0.02 * n);
        return confident ? new(best.Code, script, best.Hits, share) : null;
    }

    /// <summary>Thai has no spaces between words: count well-known words as substrings.</summary>
    private static LanguageGuess ThaiByWords(string text, int letters)
    {
        int hits = LanguageProfiles.ThaiWords.Sum(w => CountOf(text, w));
        return new("th", Script.Thai, hits >= 5 && hits >= letters / 100 ? hits : 0);
    }

    private static int CountOf(string text, string word)
    {
        int n = 0;
        for (int i = text.IndexOf(word, StringComparison.Ordinal); i >= 0; i = text.IndexOf(word, i + word.Length, StringComparison.Ordinal)) n++;
        return n;
    }

    private static List<string> Tokens(string text, Script script)
    {
        var clean = Markup().Replace(text, " ");
        return Word().Matches(clean).Select(m => LanguageProfiles.Normalize(m.Value, script)).ToList();
    }

    /// <summary>Fallback when common words don't decide: letters only some Cyrillic alphabets have.</summary>
    private static LanguageGuess? CyrillicByLetters(string text, int letters)
    {
        int Count(string set) => text.Count(set.Contains);
        double share(string set) => (double)Count(set) / letters;
        string? code =
            share("ўЎ") > 0.002 ? "be"
            : share("іїєґІЇЄҐ") > 0.005 ? "uk"
            : share("ѓќѕЃЌЅ") > 0.001 ? "mk"
            : share("ђћџљњјЂЋЏЉЊЈ") > 0.002 ? "sr"
            : share("ыэЫЭ") > 0.005 ? "ru"
            : share("ъЪ") > 0.01 ? "bg"
            : null;
        return code is null ? null : new(code, Script.Cyrillic, 0);
    }

    private static LanguageGuess ArabicByLetters(string text)
    {
        int urdu = text.Count("ٹڈڑںےھ".Contains);
        int persian = text.Count("پچژگ".Contains);
        string code = urdu > 5 ? "ur" : persian > 5 ? "fa" : "ar";
        return new(code, Script.Arabic, 0);
    }

    [GeneratedRegex(@"<[^>]*>|\{[^}]*\}")]
    private static partial Regex Markup();

    [GeneratedRegex(@"[\p{L}\p{M}]+(?:['’][\p{L}\p{M}]+)*")]
    private static partial Regex Word();
}

/// <summary>Letter counts per writing system.</summary>
internal readonly record struct ScriptCounts(
    int Latin, int Hebrew, int Arabic, int Cyrillic, int Greek, int Thai, int Devanagari, int Hangul, int Kana, int Han)
{
    public static ScriptCounts Of(string text)
    {
        int latin = 0, hebrew = 0, arabic = 0, cyrillic = 0, greek = 0, thai = 0, deva = 0, hangul = 0, kana = 0, han = 0;
        foreach (var c in text)
        {
            if (c < 0x80) { if (TextStats.IsAsciiLetter(c)) latin++; continue; }
            switch (c)
            {
                case >= '\u00C0' and <= '\u024F' when char.IsLetter(c): latin++; break;
                case >= '\u1E00' and <= '\u1EFF': latin++; break;
                case >= '\u05D0' and <= '\u05F2': hebrew++; break;
                case >= '\u0620' and <= '\u064A':
                case >= '\u066E' and <= '\u06D3':
                case >= '\u06FA' and <= '\u06FF':
                case >= '\uFB50' and <= '\uFDFF':
                case >= '\uFE70' and <= '\uFEFC': arabic++; break;
                case >= '\u0400' and <= '\u04FF': cyrillic++; break;
                case >= '\u0370' and <= '\u03FF':
                case >= '\u1F00' and <= '\u1FFF': greek++; break;
                case >= '\u0E01' and <= '\u0E4E': thai++; break;
                case >= '\u0900' and <= '\u097F': deva++; break;
                case >= '\uAC00' and <= '\uD7A3':
                case >= '\u1100' and <= '\u11FF':
                case >= '\u3130' and <= '\u318F': hangul++; break;
                case >= '\u3040' and <= '\u30FF':
                case >= '\u31F0' and <= '\u31FF':
                case >= '\uFF66' and <= '\uFF9D': kana++; break;
                case >= '\u4E00' and <= '\u9FFF':
                case >= '\u3400' and <= '\u4DBF':
                case >= '\uF900' and <= '\uFAFF': han++; break;
            }
        }
        return new(latin, hebrew, arabic, cyrillic, greek, thai, deva, hangul, kana, han);
    }
}
