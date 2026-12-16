using System.Text;

namespace SubtitleUtf8Fixer.Core;

public enum DetectedKind
{
    /// <summary>Valid UTF-8 without BOM.</summary>
    Utf8,
    /// <summary>Valid UTF-8 with BOM.</summary>
    Utf8Bom,
    /// <summary>UTF-16 (LE or BE) with BOM.</summary>
    Utf16,
    /// <summary>A legacy code page (see <see cref="DetectionResult.SourceEncoding"/>).</summary>
    Legacy,
    /// <summary>UTF-8 holding garbled text: legacy bytes misread as Latin-1/cp1252, or UTF-8 encoded twice.</summary>
    Mojibake,
    /// <summary>Not text (e.g. a VobSub .sub image stream).</summary>
    Binary,
    /// <summary>Could not be decoded with confidence; leave it alone.</summary>
    Unknown,
}

public sealed record DetectionResult(DetectedKind Kind, string? Text, string SourceEncoding, string? Note = null)
{
    public bool IsAlreadyUtf8 => Kind is DetectedKind.Utf8 or DetectedKind.Utf8Bom;
    public bool HasText => Text is not null;
}

/// <summary>
/// Works out the real encoding of a subtitle file.
/// <para>
/// A legacy file is decoded with every candidate code page, and a code page is only accepted when
/// (1) the decoded text is clearly in some language, (2) that language is normally written in this code page,
/// and (3) practically every non-ASCII character is a letter of that language or ordinary punctuation.
/// That is what stops English with a few "é" from turning into Hebrew, Polish "ł" from turning into "³",
/// and Russian from turning into Arabic.
/// </para>
/// </summary>
public static class EncodingDetector
{
    static EncodingDetector() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private static Encoding Strict(int codePage) =>
        Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    /// <param name="languageHint">Language from the file name, used only when the text itself is too short to tell.</param>
    public static DetectionResult Detect(ReadOnlySpan<byte> raw, string? languageHint = null)
    {
        if (raw.Length >= 2 && raw[0] == 0xFF && raw[1] == 0xFE)
            return new(DetectedKind.Utf16, Encoding.Unicode.GetString(raw[2..]), "utf-16le");
        if (raw.Length >= 2 && raw[0] == 0xFE && raw[1] == 0xFF)
            return new(DetectedKind.Utf16, Encoding.BigEndianUnicode.GetString(raw[2..]), "utf-16be");

        if (LooksBinary(raw))
            return new(DetectedKind.Binary, null, "binary");

        bool hasBom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
        var body = hasBom ? raw[3..] : raw;

        if (TryDecode(StrictUtf8, body, out var utf8))
        {
            if (TryRepairMojibake(utf8, out var repaired, out var source))
                return new(DetectedKind.Mojibake, repaired, source);
            return new(hasBom ? DetectedKind.Utf8Bom : DetectedKind.Utf8, utf8, hasBom ? "utf-8-bom" : "utf-8");
        }

        if (DetectLegacy(body, languageHint) is { } legacy)
            return new(DetectedKind.Legacy, legacy.Text, legacy.Encoding);

        int high = 0;
        foreach (var b in body) if (b >= 0x80) high++;
        return new(DetectedKind.Unknown, null, "unknown", $"{high} non-ASCII bytes, no code page fits");
    }

    internal static (string Text, string Encoding)? DetectLegacy(ReadOnlySpan<byte> body, string? languageHint)
    {
        (string Text, string Encoding, double Score)? best = null;

        foreach (var (cp, name, languages) in LanguageProfiles.SingleByteCodePages)
        {
            if (!TryDecode(Strict(cp), body, out var text)) continue;
            var guess = LanguageDetector.Guess(text);
            string? lang = guess?.Code;
            if (guess is null && languageHint is not null) lang = languageHint;
            if (lang is null || !languages.Contains(lang)) continue;
            var script = LanguageProfiles.ScriptOf(cp);

            // The text must be in the script this code page is for (Serbian Latin is not Cyrillic)...
            if (guess is not null && guess.Script != script) continue;
            // ...and non-Latin text must show real common words: bytes of another language decoded with the
            // wrong code page can still come out as valid letters (Macedonian as Hebrew, Chinese as Thai).
            if (guess is { Script: not Script.Latin, Evidence: < 5 } && lang != languageHint) continue;
            if (lang == "he" && !LooksLikeHebrew(text)) continue;

            double score = LanguageAlphabet.Plausibility(text, lang, script);
            if (score >= 0.95 && (best is null || score > best.Value.Score))
                best = (text, name, score);
        }
        if (best is { } b) return (b.Text, b.Encoding);

        foreach (var (cp, name, language) in LanguageProfiles.MultiByteCodePages)
        {
            if (!TryDecode(Strict(cp), body, out var text)) continue;
            if (LanguageDetector.Guess(text)?.Code != language) continue;
            double score = EastAsianScore(text, language);
            if (score >= (language == "zh" ? 0.15 : 0.2) && (best is null || score > best.Value.Score))
                best = (text, name, score);
        }
        return best is { } m ? (m.Text, m.Encoding) : null;
    }

    /// <summary>How typical the decoded text is for the language: share of kana in Japanese,
    /// of Hangul in Korean, of very common characters in Chinese.</summary>
    private static double EastAsianScore(string text, string language)
    {
        var s = ScriptCounts.Of(text);
        return language switch
        {
            "ja" => (double)s.Kana / Math.Max(1, s.Kana + s.Han),
            "ko" => (double)text.Count(LanguageProfiles.CommonHangul.Contains) / Math.Max(1, s.Hangul + s.Han + s.Kana),
            _ => (double)text.Count(LanguageProfiles.CommonChinese.Contains) / Math.Max(1, s.Han),
        };
    }

    /// <summary>Hebrew letters that sit inside Latin words are misread accents, not Hebrew.</summary>
    private static bool LooksLikeHebrew(string text)
    {
        var (letters, adjacent) = TextStats.CountScript(text, TextStats.IsHebrewLetter);
        return letters >= 50 && adjacent < 0.05 * letters;
    }

    private static bool LooksBinary(ReadOnlySpan<byte> raw)
    {
        var head = raw[..Math.Min(raw.Length, 4096)];
        if (head.Length >= 4 && head[0] == 0 && head[1] == 0 && head[2] == 1 && head[3] == 0xBA) return true;
        int nul = 0;
        foreach (var b in head) if (b == 0) nul++;
        return nul > 20;
    }

    private static bool TryDecode(Encoding enc, ReadOnlySpan<byte> bytes, out string text)
    {
        try { text = enc.GetString(bytes); return true; }
        catch (DecoderFallbackException) { text = ""; return false; }
    }

    /// <summary>
    /// Valid UTF-8 whose text makes no sense, but which turns into clear text once its characters are taken
    /// back to bytes (Latin-1/cp1252) and decoded properly: either a legacy file that was misread and saved
    /// as UTF-8 (e.g. "àðé" → "אני", "Ïðèâåò" → "Привет"), or UTF-8 encoded twice ("Ã©" → "é").
    /// </summary>
    internal static bool TryRepairMojibake(string text, out string repaired, out string source)
    {
        repaired = source = "";
        // Text that reads as a language whose letters it really uses is fine. Garbled text either reads as
        // nothing, or as a language (its plain-ASCII words survive) whose accents don't fit: "tr\u00C3\u00A8s", "sta\u00B3o".
        var guess = LanguageDetector.Guess(text);
        if (guess is not null && LanguageAlphabet.Plausibility(text, guess.Code, guess.Script) >= 0.9) return false;
        int high = text.Count(c => c >= '\u0080' && c <= '\u00FF');
        if (high < 10 || !ToLatinBytes(text, out var bytes)) return false;

        if (TryDecode(StrictUtf8, bytes, out var twice) && twice != text && LanguageDetector.Guess(twice) is { } g
            && LanguageAlphabet.Plausibility(twice, g.Code, g.Script) >= 0.95)
        {
            (repaired, source) = (twice, "utf-8 (double-encoded)");
            return true;
        }
        if (DetectLegacy(bytes, null) is { } legacy && legacy.Text != text && LanguageDetector.Guess(legacy.Text) is not null)
        {
            (repaired, source) = (legacy.Text, $"utf-8 (garbled {legacy.Encoding})");
            return true;
        }
        return false;
    }

    private static bool ToLatinBytes(string text, out byte[] bytes)
    {
        var cp1252 = Strict(1252);
        var list = new List<byte>(text.Length);
        var one = new char[1];
        foreach (var c in text)
        {
            if (c == '\uFEFF') continue;
            if (c < 256) { list.Add((byte)c); continue; }
            one[0] = c;
            try { list.AddRange(cp1252.GetBytes(one)); }
            catch (EncoderFallbackException) { bytes = []; return false; }
        }
        bytes = [.. list];
        return true;
    }
}

/// <summary>Is a decoded character something this language really uses?</summary>
internal static class LanguageAlphabet
{
    private static readonly HashSet<char> Symbols = [..
        "\u00A0¡¢£¤¥¦§¨©ª«¬\u00AD®¯°±²³´µ¶·¸¹º»¼½¾¿‘’‚“”„†‡•…‰‹›€™–—˜ˆ♪♫№" +
        "\u200C\u200D\u200E\u200F\u202A\u202B\u202C\u202D\u202E،؛؟٪׳״"];

    /// <summary>May appear between two letters (apostrophes, joiners, direction marks).</summary>
    private static readonly HashSet<char> InWord = [.. "’'·\u00AD\u00A0\u200C\u200D\u200E\u200F׳״"];

    private static readonly HashSet<string> Latin = [.. LanguageProfiles.All.Where(p => p.Script == Script.Latin).Select(p => p.Code), "bs"];

    /// <summary>Share of non-ASCII characters that are letters of <paramref name="language"/> or normal punctuation.</summary>
    public static double Plausibility(string text, string language, Script script)
    {
        int nonAscii = 0, ok = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c < 0x80 || c == '\uFEFF') continue;
            nonAscii++;
            bool letter = IsLetterOf(c, language, script) && (script != Script.Latin || SitsInLatinWord(text, i));
            if (letter || IsPunctuation(text, i)) ok++;
        }
        return nonAscii == 0 ? 1 : (double)ok / nonAscii;
    }

    /// <summary>
    /// Accented Latin letters live in words that also have plain letters ("café", "tří", "žēl") or in very short
    /// words ("à", "už"). Longer words made only of accented letters ("àðé äëé èåá") are another script
    /// misread as Latin-1.
    /// </summary>
    private static bool SitsInLatinWord(string text, int i)
    {
        int start = i, end = i;
        while (start > 0 && char.IsLetter(text[start - 1])) start--;
        while (end + 1 < text.Length && char.IsLetter(text[end + 1])) end++;
        if (end - start + 1 <= 2) return true;
        for (int k = start; k <= end; k++)
            if (TextStats.IsAsciiLetter(text[k])) return true;
        return false;
    }

    private static bool IsLetterOf(char c, string language, Script script) => language switch
    {
        _ when script == Script.Latin => Latin.Contains(language) && IsLatinLetter(c, language),
        "he" => c is >= '\u0591' and <= '\u05F4' || c is >= '\uFB1D' and <= '\uFB4F',
        "ar" or "fa" or "ur" => c is >= '\u0600' and <= '\u06FF' || c is >= '\u0750' and <= '\u077F'
                                || c is >= '\uFB50' and <= '\uFDFF' || c is >= '\uFE70' and <= '\uFEFF',
        "ru" or "uk" or "bg" or "mk" or "be" => c is >= '\u0400' and <= '\u04FF',
        "sr" => c is >= '\u0400' and <= '\u04FF',
        "el" => c is >= '\u0370' and <= '\u03FF' || c is >= '\u1F00' and <= '\u1FFF',
        "th" => c is >= '\u0E00' and <= '\u0E7F',
        _ => false,
    };

    private static bool IsLatinLetter(char c, string language)
    {
        if (c is >= '\u00C0' and <= '\u00FF' && c != '\u00D7' && c != '\u00F7') return true; // Latin-1 letters: names, loanwords
        if ("œŒšŠžŽŸƒ".Contains(c)) return true;                                               // the other cp1252 letters
        if (language == "tr" && c is '\u0130' or '\u0131') return true;
        return LanguageProfiles.LatinExtras.TryGetValue(language, out var extra) && extra.Contains(char.ToLowerInvariant(c));
    }

    /// <summary>Punctuation is fine, but not wedged between two letters: "sta³o" is a misread "stało".</summary>
    private static bool IsPunctuation(string text, int i)
    {
        char c = text[i];
        if (InWord.Contains(c)) return true;
        if (!Symbols.Contains(c)) return false;
        bool letterBefore = i > 0 && char.IsLetter(text[i - 1]);
        bool letterAfter = i + 1 < text.Length && char.IsLetter(text[i + 1]);
        return !(letterBefore && letterAfter);
    }
}
