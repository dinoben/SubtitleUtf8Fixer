using System.Text;
using static SubtitleUtf8Fixer.Core.Tests.Fixtures;

namespace SubtitleUtf8Fixer.Core.Tests;

public class EncodingDetectorTests
{
    [Fact]
    public void Hebrew_cp1255_is_detected()
    {
        var text = Srt(Hebrew);
        var r = EncodingDetector.Detect(Cp(1255).GetBytes(text));
        Assert.Equal(DetectedKind.Legacy, r.Kind);
        Assert.Equal("windows-1255", r.SourceEncoding);
        Assert.Equal(text, r.Text);
    }

    [Fact]
    public void English_with_a_few_accents_is_not_mistaken_for_Hebrew()
    {
        // Regression: "résumé" used to come out as "rיsumי".
        var text = Srt(EnglishFewAccents);
        var r = EncodingDetector.Detect(Cp(1252).GetBytes(text));
        Assert.Equal("windows-1252", r.SourceEncoding);
        Assert.Contains("résumé", r.Text);
    }

    [Fact]
    public void Danish_is_not_mistaken_for_Hebrew()
    {
        // Regression: "røvhuller" used to come out as "rרvhuller".
        var text = Srt(Danish, 200);
        var r = EncodingDetector.Detect(Cp(1252).GetBytes(text));
        Assert.Equal("windows-1252", r.SourceEncoding);
        Assert.Contains("røvhuller", r.Text);
    }

    [Fact]
    public void Russian_cp1251_is_detected()
    {
        var text = Srt(Russian);
        var r = EncodingDetector.Detect(Cp(1251).GetBytes(text));
        Assert.Equal("windows-1251", r.SourceEncoding);
        Assert.Equal(text, r.Text);
    }

    [Fact]
    public void Utf16_with_bom_is_detected()
    {
        var text = Srt(["♪ Oh, what a night ♪", "You know what the answer is."]);
        var r = EncodingDetector.Detect([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(text)]);
        Assert.Equal(DetectedKind.Utf16, r.Kind);
        Assert.Equal(text, r.Text);
    }

    [Fact]
    public void Garbled_hebrew_inside_utf8_is_repaired()
    {
        var text = Srt(Hebrew);
        var r = EncodingDetector.Detect(Mojibake(text));
        Assert.Equal(DetectedKind.Mojibake, r.Kind);
        Assert.Equal(text, r.Text);
    }

    [Fact]
    public void French_utf8_with_many_accents_is_left_alone()
    {
        var text = Srt(French, 60);
        var r = EncodingDetector.Detect(Encoding.UTF8.GetBytes(text));
        Assert.Equal(DetectedKind.Utf8, r.Kind);
        Assert.Equal(text, r.Text);
    }

    [Fact]
    public void Utf8_bom_is_reported()
    {
        var text = Srt(Hebrew);
        var r = EncodingDetector.Detect([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(text)]);
        Assert.Equal(DetectedKind.Utf8Bom, r.Kind);
        Assert.Equal(text, r.Text);
    }

    [Fact]
    public void Vobsub_stream_is_binary()
    {
        var bytes = new byte[8192];
        bytes[2] = 1; bytes[3] = 0xBA;
        Assert.Equal(DetectedKind.Binary, EncodingDetector.Detect(bytes).Kind);
    }
}
