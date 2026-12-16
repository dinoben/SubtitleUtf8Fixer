using System.Text;
using static SubtitleUtf8Fixer.Core.Tests.Fixtures;

namespace SubtitleUtf8Fixer.Core.Tests;

public class SubtitleProcessorTests : IDisposable
{
    private readonly TempDir _dir = new();
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Hebrew_cp1255_gets_a_utf8_he_copy_and_the_original_is_untouched()
    {
        var text = Srt(Hebrew);
        var src = Write(_dir, "Movie.srt", Cp(1255).GetBytes(text));
        var stamp = new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(src, stamp);
        var hashBefore = Sha(src);

        var r = SubtitleProcessor.Process(src);

        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("Movie.he.srt"), r.OutputPath);
        Assert.Equal("he", r.Language);
        Assert.Equal("windows-1255", r.SourceEncoding);
        Assert.Equal(text, ReadUtf8(r.OutputPath!));
        Assert.Equal(hashBefore, Sha(src));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(src));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(r.OutputPath!));
        Assert.Equal(2, Directory.GetFiles(_dir.Path).Length); // no temp file left behind
    }

    [Fact]
    public void English_with_accents_gets_an_en_copy_with_correct_letters()
    {
        var src = Write(_dir, "Office.Space.srt", Cp(1252).GetBytes(Srt(EnglishFewAccents)));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("Office.Space.en.srt"), r.OutputPath);
        var output = ReadUtf8(r.OutputPath!);
        Assert.Contains("résumé", output);
        Assert.DoesNotContain("י", output);
    }

    [Fact]
    public void Danish_is_detected_and_converted()
    {
        var src = Write(_dir, "Cube 2 - Hypercube.sub", Cp(1252).GetBytes(Srt(Danish, 200)));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("Cube 2 - Hypercube.da.sub"), r.OutputPath);
        Assert.Contains("røvhuller", ReadUtf8(r.OutputPath!));
    }

    [Fact]
    public void Text_in_no_known_language_is_skipped()
    {
        var src = Write(_dir, "Movie.srt", Cp(1252).GetBytes(Srt(["Zzxq vrrbl ékkmp drøfft.", "Qwyrr plønk zéxx brmm."], 100)));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Skipped, r.Action);
        Assert.Single(Directory.GetFiles(_dir.Path));
    }

    [Fact]
    public void Danish_with_a_language_tag_in_its_name_is_converted()
    {
        var src = Write(_dir, "Cube 2 - Hypercube.Danish.sub", Cp(1252).GetBytes(Srt(Danish, 200)));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("Cube 2 - Hypercube.da.sub"), r.OutputPath);
        Assert.Contains("røvhuller", ReadUtf8(r.OutputPath!));
    }

    [Fact]
    public void Utf16_gets_converted()
    {
        var text = Srt(["♪ Oh, what a night ♪", "You know what the answer is, don't you?", "It is what it is."]);
        var src = Write(_dir, "Ralph.Eng.srt", [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(text)]);
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("Ralph.en.srt"), r.OutputPath);
        Assert.Equal(text, ReadUtf8(r.OutputPath!));
    }

    [Fact]
    public void Garbled_hebrew_gets_a_repaired_copy()
    {
        var text = Srt(Hebrew);
        var src = Write(_dir, "Ghostbusters 2.srt", Mojibake(text));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("Ghostbusters 2.he.srt"), r.OutputPath);
        Assert.Equal(text, ReadUtf8(r.OutputPath!));
    }

    [Fact]
    public void Utf8_hebrew_without_a_tag_is_duplicated_with_the_tag()
    {
        var text = Srt(Hebrew);
        var src = Write(_dir, "Movie.srt", Encoding.UTF8.GetBytes(text));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("Movie.he.srt"), r.OutputPath);
        Assert.Equal(text, ReadUtf8(r.OutputPath!));
    }

    [Fact]
    public void Utf8_with_a_tag_needs_nothing()
    {
        var src = Write(_dir, "Movie.he.srt", Encoding.UTF8.GetBytes(Srt(Hebrew)));
        Assert.Equal(ProcessAction.NothingToDo, SubtitleProcessor.Process(src).Action);
        Assert.Single(Directory.GetFiles(_dir.Path));
    }

    [Fact]
    public void Utf8_with_a_wrong_tag_is_flagged()
    {
        var src = Write(_dir, "Ruby.English.srt", Encoding.UTF8.GetBytes(Srt(Hebrew)));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Skipped, r.Action);
        Assert.Equal("he", r.Language);
        Assert.Single(Directory.GetFiles(_dir.Path));
    }

    [Fact]
    public void Tagged_legacy_file_gets_normalised_tag()
    {
        var src = Write(_dir, "X.Heb.srt", Cp(1255).GetBytes(Srt(Hebrew)));
        Assert.Equal(_dir.File("X.he.srt"), SubtitleProcessor.Process(src).OutputPath);
    }

    [Fact]
    public void Legacy_file_already_named_he_gets_utf8_he_copy()
    {
        var src = Write(_dir, "X.he.srt", Cp(1255).GetBytes(Srt(Hebrew)));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal(_dir.File("X.utf8.he.srt"), r.OutputPath);
    }

    [Fact]
    public void Existing_target_is_never_overwritten()
    {
        var src = Write(_dir, "Movie.srt", Cp(1255).GetBytes(Srt(Hebrew)));
        var existing = Write(_dir, "Movie.he.srt", Encoding.UTF8.GetBytes("keep me"));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.NothingToDo, r.Action);
        Assert.Equal("keep me", File.ReadAllText(existing));
    }

    [Fact]
    public void Processing_is_idempotent()
    {
        var src = Write(_dir, "Movie.srt", Cp(1255).GetBytes(Srt(Hebrew)));
        var first = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, first.Action);
        Assert.Equal(ProcessAction.NothingToDo, SubtitleProcessor.Process(src).Action);
        Assert.Equal(ProcessAction.NothingToDo, SubtitleProcessor.Process(first.OutputPath!).Action);
        Assert.Equal(2, Directory.GetFiles(_dir.Path).Length);
    }

    [Fact]
    public void Vobsub_is_ignored()
    {
        var bytes = new byte[8192];
        bytes[2] = 1; bytes[3] = 0xBA;
        var src = Write(_dir, "Movie.sub", bytes);
        Assert.Equal(ProcessAction.NothingToDo, SubtitleProcessor.Process(src).Action);
        Assert.Single(Directory.GetFiles(_dir.Path));
    }

    [Fact]
    public void Russian_gets_ru_copy()
    {
        var src = Write(_dir, "Movie.srt", Cp(1251).GetBytes(Srt(Russian, 40)));
        var r = SubtitleProcessor.Process(src);
        Assert.Equal(ProcessAction.Created, r.Action);
        Assert.Equal("ru", r.Language);
    }

    [Fact]
    public void File_locked_for_writing_by_another_process_can_still_be_read()
    {
        var src = Write(_dir, "Movie.srt", Cp(1255).GetBytes(Srt(Hebrew)));
        using var holder = new FileStream(src, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        Assert.Equal(ProcessAction.Created, SubtitleProcessor.Process(src).Action);
    }
}
