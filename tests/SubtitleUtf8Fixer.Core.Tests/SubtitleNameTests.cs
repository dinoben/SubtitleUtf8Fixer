namespace SubtitleUtf8Fixer.Core.Tests;

public class SubtitleNameTests
{
    [Theory]
    [InlineData("Movie.srt", null)]
    [InlineData("Movie.2016.1080p.BluRay.x264.DTS-JYK.srt", null)]
    [InlineData("Just.Do.It.srt", null)]
    [InlineData("Movie.he.srt", "he")]
    [InlineData("Movie.Heb.srt", "he")]
    [InlineData("Movie.Hebrew.srt", "he")]
    [InlineData("Movie.He.srt", "he")]
    [InlineData("Movie.En.srt", "en")]
    [InlineData("Movie.Eng.srt", "en")]
    [InlineData("Movie.English.srt", "en")]
    [InlineData("Movie.he.forced.srt", "he")]
    [InlineData("Movie.en.sdh.srt", "en")]
    [InlineData("English.srt", "en")]
    [InlineData("2_English.srt", "en")]
    [InlineData("English(SDH).srt", "en")]
    [InlineData("Cube_Eng.srt", "en")]
    [InlineData("Movie [Eng].srt", "en")]
    [InlineData("Movie.da.sub", "da")]
    [InlineData("Movie.pt-BR.srt", "pt")]
    [InlineData("Movie.zh-TW.srt", "zh")]
    [InlineData("Movie.zh-Hans.srt", "zh")]
    [InlineData("Movie.en_US.srt", "en")]
    [InlineData("Movie.es-419.srt", "es")]
    [InlineData("Movie.pb.srt", "pt")]
    [InlineData("Movie.chs.srt", "zh")]
    [InlineData("Movie.Ukrainian.srt", "uk")]
    [InlineData("Movie.UK.srt", null)]
    [InlineData("Let.It.Be.srt", null)]
    [InlineData("Rocky.VI.srt", null)]
    public void Finds_existing_language_tag(string file, string? expected)
    {
        Assert.Equal(expected, SubtitleName.Parse(Path.Combine(@"C:\x", file)).TagLanguage);
    }

    [Theory]
    [InlineData("Movie.srt", "he", "Movie.he.srt")]
    [InlineData("Movie.Heb.srt", "he", "Movie.he.srt")]
    [InlineData("Movie.he.srt", "he", "Movie.utf8.he.srt")]
    [InlineData("Movie.HE.srt", "he", "Movie.utf8.he.srt")]
    [InlineData("Movie.Heb.forced.srt", "he", "Movie.he.forced.srt")]
    [InlineData("Cube_Eng.srt", "en", "Cube_Eng.en.srt")]
    [InlineData("Movie.pt-BR.srt", "pt", "Movie.pt.srt")]
    [InlineData("Movie.English.srt", "he", "Movie.he.srt")]
    public void Builds_output_name(string file, string lang, string expected)
    {
        var output = SubtitleName.Parse(Path.Combine(@"C:\x", file)).BuildOutputPath(lang);
        Assert.Equal(Path.Combine(@"C:\x", expected), output);
    }

    [Theory]
    [InlineData("a.srt", true)]
    [InlineData("a.SRT", true)]
    [InlineData("a.ass", true)]
    [InlineData("a.srt.bak", false)]
    [InlineData("a.srt.!qB", false)]
    [InlineData(".abc.subfix.tmp", false)]
    [InlineData("a.idx", false)]
    public void Recognises_subtitle_files(string file, bool expected) =>
        Assert.Equal(expected, SubtitleName.IsSubtitleFile(file));
}
