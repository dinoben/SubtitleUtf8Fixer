namespace SubtitleUtf8Fixer.Core;

internal static class TextStats
{
    public static bool IsHebrewLetter(char c) => c >= '\u05D0' && c <= '\u05EA';
    public static bool IsArabicLetter(char c) => c >= '\u0621' && c <= '\u064A';
    public static bool IsCyrillicLetter(char c) => c >= '\u0400' && c <= '\u04FF';
    public static bool IsAsciiLetter(char c) => (c | 0x20) >= 'a' && (c | 0x20) <= 'z';

    public static bool HasLatinNeighbour(string text, int i) =>
        (i > 0 && IsAsciiLetter(text[i - 1])) || (i + 1 < text.Length && IsAsciiLetter(text[i + 1]));

    public static (int Letters, int AdjacentToLatin) CountScript(string text, Func<char, bool> isLetter)
    {
        int letters = 0, adjacent = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (!isLetter(text[i])) continue;
            letters++;
            if (HasLatinNeighbour(text, i)) adjacent++;
        }
        return (letters, adjacent);
    }

    public static int Count(string text, Func<char, bool> predicate)
    {
        int n = 0;
        foreach (var c in text) if (predicate(c)) n++;
        return n;
    }
}
