using System.Security.Cryptography;
using System.Text;

namespace SubtitleUtf8Fixer.Core.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "subfix-tests-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public string File(string name) => System.IO.Path.Combine(Path, name);
    public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
}

internal static class Fixtures
{
    static Fixtures() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static Encoding Cp(int cp) => Encoding.GetEncoding(cp);

    public static readonly string[] Hebrew =
    [
        "שלום, מה שלומך היום?",
        "אני לא יודע מה לעשות עכשיו.",
        "בוא נלך הביתה לפני שיהיה מאוחר מדי.",
        "תודה רבה על העזרה שלך!",
    ];

    public static readonly string[] EnglishFewAccents =
    [
        "I have to get my résumé ready.",
        "You know what the problem is?",
        "It's not that easy, my friend.",
        "Don't worry about it, I'm fine.",
        "Is that the café on the corner?",
    ];

    public static readonly string[] Danish =
    [
        "Jeg vil have en chance som alle andre.",
        "Herre gud. I røvhuller.",
        "Vær så venlig, åbn døren nu.",
        "Hvad sker der her? Søren går hjem.",
    ];

    public static readonly string[] French =
    [
        "Il était déjà là, à côté de l'église.",
        "Où êtes-vous allé après la fête?",
        "Ça m'a vraiment touché, très ému.",
    ];

    public static readonly string[] Russian =
    [
        "Привет, как дела? Я не знаю, что делать.",
        "Мы должны уйти отсюда прямо сейчас.",
        "Ты понимаешь, что это значит для нас?",
    ];

    /// <summary>A small SRT document cycling through the given lines.</summary>
    public static string Srt(string[] lines, int cues = 30)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < cues; i++)
        {
            var t = TimeSpan.FromSeconds(i * 3);
            sb.Append(i + 1).Append("\r\n")
              .Append($"{t:hh\\:mm\\:ss},000 --> {t + TimeSpan.FromSeconds(2):hh\\:mm\\:ss},500\r\n")
              .Append(lines[i % lines.Length]).Append("\r\n\r\n");
        }
        return sb.ToString();
    }

    public static string Write(TempDir dir, string name, byte[] bytes)
    {
        var path = dir.File(name);
        System.IO.File.WriteAllBytes(path, bytes);
        return path;
    }

    public static string Sha(string path) => Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(path)));

    public static string ReadUtf8(string path)
    {
        var bytes = System.IO.File.ReadAllBytes(path);
        Assert.True(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "output must start with a UTF-8 BOM");
        return new UTF8Encoding(false, true).GetString(bytes, 3, bytes.Length - 3);
    }

    /// <summary>Hebrew saved as cp1255, misread as Latin-1 and saved again as UTF-8.</summary>
    public static byte[] Mojibake(string text) => Encoding.UTF8.GetBytes(Encoding.Latin1.GetString(Cp(1255).GetBytes(text)));
}
