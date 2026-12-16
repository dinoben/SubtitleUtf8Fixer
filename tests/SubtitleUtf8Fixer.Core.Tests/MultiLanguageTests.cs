using System.Text;
using static SubtitleUtf8Fixer.Core.Tests.Fixtures;

namespace SubtitleUtf8Fixer.Core.Tests;

public class MultiLanguageTests : IDisposable
{
    private readonly TempDir _dir = new();
    public void Dispose() => _dir.Dispose();

    public static TheoryData<string> AllSamples() => [.. Samples.Lines.Keys];

    [Theory]
    [MemberData(nameof(AllSamples))]
    public void Detects_language_of_utf8_text(string sample)
    {
        var text = Srt(Samples.Lines[sample], 40);
        Assert.Equal(Samples.CodeOf(sample), LanguageDetector.Detect(text));
    }

    /// <summary>Each language in the legacy encoding it is typically saved in.</summary>
    public static TheoryData<string, int, string> LegacyCases() => new()
    {
        { "en", 1252, "windows-1252" }, { "fr", 1252, "windows-1252" }, { "es", 1252, "windows-1252" },
        { "pt", 1252, "windows-1252" }, { "it", 1252, "windows-1252" }, { "de", 1252, "windows-1252" },
        { "nl", 1252, "windows-1252" }, { "sv", 1252, "windows-1252" }, { "da", 1252, "windows-1252" },
        { "no", 1252, "windows-1252" }, { "fi", 1252, "windows-1252" },
        { "pl", 1250, "windows-1250" }, { "cs", 1250, "windows-1250" }, { "sk", 1250, "windows-1250" },
        { "hu", 1250, "windows-1250" }, { "ro", 1250, "windows-1250" }, { "hr", 1250, "windows-1250" },
        { "sr", 1250, "windows-1250" }, { "sl", 1250, "windows-1250" },
        { "tr", 1254, "windows-1254" },
        { "lt", 1257, "windows-1257" }, { "lv", 1257, "windows-1257" },
        // Estonian õäöü are the same bytes in 1252 and 1257, so the text is identical either way.
        { "et", 1257, "windows-1252" },
        { "ru", 1251, "windows-1251" }, { "uk", 1251, "windows-1251" }, { "bg", 1251, "windows-1251" },
        { "sr-Cyrl", 1251, "windows-1251" }, { "mk", 1251, "windows-1251" },
        { "el", 1253, "windows-1253" },
        { "he", 1255, "windows-1255" },
        { "ar", 1256, "windows-1256" }, { "fa", 1256, "windows-1256" },
        { "th", 874, "windows-874" },
        { "ja", 932, "shift_jis" }, { "zh-Hans", 936, "gbk" }, { "zh-Hant", 950, "big5" }, { "ko", 949, "cp949" },
    };

    [Theory]
    [MemberData(nameof(LegacyCases))]
    public void Converts_legacy_encoding_and_names_the_language(string sample, int codePage, string encodingName)
    {
        var text = Srt(Samples.Lines[sample], 40);
        if (sample == "fa") text = text.Replace('\u06CC', '\u064A'); // Persian yeh isn't in cp1256; Arabic yeh is used there
        var src = Write(_dir, "Movie.srt", Cp(codePage).GetBytes(text));

        var r = SubtitleProcessor.Process(src);

        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(encodingName, r.SourceEncoding);
        Assert.Equal(Samples.CodeOf(sample), r.Language);
        Assert.Equal(_dir.File($"Movie.{Samples.CodeOf(sample)}.srt"), r.OutputPath);
        Assert.Equal(text, ReadUtf8(r.OutputPath!));
    }

    [Fact]
    public void Polish_is_not_read_as_Western()
    {
        // In cp1252 the Polish letters would become "sta³o", "wiêc", "¿e".
        var text = Srt(Samples.Lines["pl"], 40);
        var r = EncodingDetector.Detect(Cp(1250).GetBytes(text));
        Assert.Equal("windows-1250", r.SourceEncoding);
        Assert.Contains("się", r.Text);
    }

    [Fact]
    public void Russian_is_not_read_as_Arabic()
    {
        var r = EncodingDetector.Detect(Cp(1251).GetBytes(Srt(Samples.Lines["ru"], 40)));
        Assert.Equal("windows-1251", r.SourceEncoding);
    }

    [Fact]
    public void Garbled_cyrillic_inside_utf8_is_repaired()
    {
        var text = Srt(Samples.Lines["ru"], 40);
        var garbled = Encoding.UTF8.GetBytes(Encoding.Latin1.GetString(Cp(1251).GetBytes(text)));
        var r = EncodingDetector.Detect(garbled);
        Assert.Equal(DetectedKind.Mojibake, r.Kind);
        Assert.Equal(text, r.Text);
    }

    [Fact]
    public void Garbled_hebrew_with_english_credit_lines_is_still_repaired()
    {
        // Regression (a real file): English credit lines made the garbled Hebrew look like "English with accents".
        var lines = Samples.Lines["he"].Concat(["Subtitles synced by John for the BluRay release", "Visit our website for more subtitles"]).ToArray();
        var text = Srt(lines, 40);
        var r = EncodingDetector.Detect(Mojibake(text));
        Assert.Equal(DetectedKind.Mojibake, r.Kind);
        Assert.Equal(text, r.Text);
    }

    [Fact]
    public void Double_encoded_utf8_is_repaired()
    {
        var text = Srt(Samples.Lines["fr"], 40);
        var twice = Encoding.UTF8.GetBytes(Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(text)));
        var r = EncodingDetector.Detect(twice);
        Assert.Equal(DetectedKind.Mojibake, r.Kind);
        Assert.Equal("utf-8 (double-encoded)", r.SourceEncoding);
        Assert.Equal(text, r.Text);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("ja")]
    [InlineData("hi")]
    [InlineData("vi")]
    public void Untagged_utf8_gets_a_copy_with_the_detected_code(string sample)
    {
        var src = Write(_dir, "Movie.srt", Encoding.UTF8.GetBytes(Srt(Samples.Lines[sample], 40)));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File($"Movie.{sample}.srt"), r.OutputPath);
    }

    [Fact]
    public void Sibling_language_in_the_name_is_trusted()
    {
        // Serbian (Latin) text in a file named Croatian: close enough that the name wins, no warning.
        var src = Write(_dir, "Movie.Croatian.srt", Cp(1250).GetBytes(Srt(Samples.Lines["sr"], 40)));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("Movie.hr.srt"), r.OutputPath);
    }

    [Fact]
    public void Short_file_uses_the_language_in_its_name()
    {
        // Too little text to detect French, but the name says so and the encoding fits.
        var src = Write(_dir, "Movie.French.srt", Cp(1252).GetBytes("1\r\n00:00:01,000 --> 00:00:02,000\r\nDéjà vu.\r\n"));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("Movie.fr.srt"), r.OutputPath);
        Assert.Contains("Déjà vu", ReadUtf8(r.OutputPath!));
    }
}
