using Xunit;

namespace Deckle.Movies.Tests;

[Trait("Category", "unit")]
public sealed class FilmSheetTests
{
    private const string Dir = @"C:\Code\films";

    private static FilmTrack Video(ulong number = 1) =>
        new(number, FilmTrackKind.Video, 1, "V_MPEG4/ISO/AVC", "Main picture", "und", "und", true, true, false, false,
            new VideoSettings(1920, 1080), null);

    private static FilmTrack Audio(
        ulong number = 2, string? writtenLanguage = "fre", ulong? writtenChannels = 6, double? writtenFrequency = 48000,
        double? output = 96000, ulong? depth = 24, bool? writtenDefault = true, bool? writtenForced = false,
        string? name = "Surround") =>
        new(number, FilmTrackKind.Audio, 2, "A_AC3", name, writtenLanguage ?? "eng", writtenLanguage,
            writtenDefault ?? true, writtenDefault, writtenForced ?? false, writtenForced, null,
            new AudioSettings(writtenChannels ?? 1, writtenChannels, writtenFrequency ?? 8000, writtenFrequency,
                output, 48000, depth));

    private static FilmEntry Entry(FilmDescription description, string file = "night-train.mkv") =>
        new(Path.Combine(Dir, file), Dir, FilmReading.Read(description));

    private static FilmDescription Description(string? title = "Harbour Lights", params FilmTrack[] tracks) =>
        new(title, 7103.4, "muxer 1.0", "writer 2.0", tracks);

    private static SheetSection Section(FilmSheet sheet, string startsWith) =>
        Assert.Single(sheet.Sections, s => s.Title.StartsWith(startsWith, StringComparison.Ordinal));

    private static SheetRow Row(SheetSection section, string label) => Assert.Single(section.Rows, r => r.Label == label);

    [Fact]
    public void HeadingIsTheWrittenTitleAndTheFileNameIsTheSubheading()
    {
        FilmSheet sheet = FilmSheet.For(Entry(Description("Harbour Lights")));

        Assert.Equal("Harbour Lights", sheet.Heading);
        Assert.Equal("night-train.mkv", sheet.Subheading);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void WithoutAWrittenTitleTheHeadingIsTheFileNameAndThereIsNoSubheading(string? title)
    {
        FilmSheet sheet = FilmSheet.For(Entry(Description(title)));

        Assert.Equal("night-train", sheet.Heading);
        Assert.Null(sheet.Subheading);
    }

    [Fact]
    public void FileSectionSaysTheFileAndWhatItWrites()
    {
        FilmSheet sheet = FilmSheet.For(Entry(Description("Harbour Lights")));

        SheetSection file = sheet.Sections[0];
        Assert.Equal("File", file.Title);
        Assert.Equal(
            [("File name", "night-train.mkv"), ("Folder", Dir), ("Title", "Harbour Lights"), ("Duration", "1:58:23"),
             ("Muxing application", "muxer 1.0"), ("Writing application", "writer 2.0")],
            file.Rows.Select(r => (r.Label, r.Value)).ToArray());
        Assert.All(file.Rows, r => Assert.Equal(SheetValueSource.Written, r.Source));
    }

    [Fact]
    public void ValuesTheFileLeavesOutReadNoneWrittenAndStayWritten()
    {
        var description = new FilmDescription(null, null, null, null, []);
        SheetSection file = FilmSheet.For(Entry(description)).Sections[0];

        foreach (string label in new[] { "Title", "Duration", "Muxing application", "Writing application" })
        {
            SheetRow row = Row(file, label);
            Assert.Equal("None written", row.Value);
            Assert.Equal(SheetValueSource.Written, row.Source);
        }
    }

    [Fact]
    public void ATrackIsASectionTitledByItsNumberKindAndCode_InFileOrder()
    {
        FilmSheet sheet = FilmSheet.For(Entry(Description("T", Video(1), Audio(2),
            new FilmTrack(3, FilmTrackKind.Subtitle, 17, "S_TEXT/UTF8", null, "eng", "eng", false, false, false, false, null, null),
            new FilmTrack(4, FilmTrackKind.Other, 33, "B_X", null, "eng", "eng", false, false, false, false, null, null))));

        Assert.Equal(
            ["File", "Track 1 · Video (1)", "Track 2 · Audio (2)", "Track 3 · Subtitles (17)", "Track 4 · Other (33)"],
            sheet.Sections.Select(s => s.Title).ToArray());
    }

    [Fact]
    public void AFullyWrittenVideoTrackSaysEveryRowAsWritten()
    {
        SheetSection track = Section(FilmSheet.For(Entry(Description("T", Video()))), "Track 1");

        Assert.Equal(
            [("Format", "V_MPEG4/ISO/AVC"), ("Name", "Main picture"), ("Language", "und"), ("Default track", "Yes"),
             ("Forced", "No"), ("Image size", "1920 × 1080")],
            track.Rows.Select(r => (r.Label, r.Value)).ToArray());
        Assert.All(track.Rows, r => Assert.Equal(SheetValueSource.Written, r.Source));
    }

    [Fact]
    public void AFullyWrittenAudioTrackSaysEveryRowAsWritten()
    {
        SheetSection track = Section(FilmSheet.For(Entry(Description("T", Audio()))), "Track 2");

        Assert.Equal(
            [("Format", "A_AC3"), ("Name", "Surround"), ("Language", "fre"), ("Default track", "Yes"), ("Forced", "No"),
             ("Channels", "6"), ("Sampling frequency", "48000 Hz"), ("Output sampling frequency", "96000 Hz"),
             ("Bit depth", "24 bit")],
            track.Rows.Select(r => (r.Label, r.Value)).ToArray());
        Assert.All(track.Rows, r => Assert.Equal(SheetValueSource.Written, r.Source));
    }

    [Fact]
    public void ALanguageTheFileDidNotWriteIsFormatDefault()
    {
        SheetRow row = Row(Section(FilmSheet.For(Entry(Description("T", Audio(writtenLanguage: null)))), "Track 2"), "Language");

        Assert.Equal("eng", row.Value);
        Assert.Equal(SheetValueSource.FormatDefault, row.Source);
    }

    [Fact]
    public void ADefaultFlagTheFileDidNotWriteIsFormatDefault()
    {
        SheetRow row = Row(Section(FilmSheet.For(Entry(Description("T", Audio(writtenDefault: null)))), "Track 2"), "Default track");

        Assert.Equal("Yes", row.Value);
        Assert.Equal(SheetValueSource.FormatDefault, row.Source);
    }

    [Fact]
    public void AForcedFlagTheFileDidNotWriteIsFormatDefault()
    {
        SheetRow row = Row(Section(FilmSheet.For(Entry(Description("T", Audio(writtenForced: null)))), "Track 2"), "Forced");

        Assert.Equal("No", row.Value);
        Assert.Equal(SheetValueSource.FormatDefault, row.Source);
    }

    [Fact]
    public void ChannelsTheFileDidNotWriteAreFormatDefault()
    {
        SheetRow row = Row(Section(FilmSheet.For(Entry(Description("T", Audio(writtenChannels: null)))), "Track 2"), "Channels");

        Assert.Equal("1", row.Value);
        Assert.Equal(SheetValueSource.FormatDefault, row.Source);
    }

    [Fact]
    public void ASamplingFrequencyTheFileDidNotWriteIsFormatDefault()
    {
        SheetRow row = Row(Section(FilmSheet.For(Entry(Description("T", Audio(writtenFrequency: null)))), "Track 2"), "Sampling frequency");

        Assert.Equal("8000 Hz", row.Value);
        Assert.Equal(SheetValueSource.FormatDefault, row.Source);
    }

    [Fact]
    public void AFractionalFrequencyKeepsItsDecimalsWithAPoint()
    {
        SheetRow row = Row(Section(FilmSheet.For(Entry(Description("T", Audio(writtenFrequency: 44100.5)))), "Track 2"), "Sampling frequency");

        Assert.Equal("44100.5 Hz", row.Value);
    }

    [Fact]
    public void OptionalAudioRowsAreAbsentWhenTheFileWritesNone()
    {
        SheetSection track = Section(FilmSheet.For(Entry(Description("T", Audio(output: null, depth: null)))), "Track 2");

        Assert.DoesNotContain(track.Rows, r => r.Label == "Output sampling frequency");
        Assert.DoesNotContain(track.Rows, r => r.Label == "Bit depth");
    }

    [Fact]
    public void ATrackWithoutANameReadsNoneWritten()
    {
        SheetRow row = Row(Section(FilmSheet.For(Entry(Description("T", Audio(name: null)))), "Track 2"), "Name");

        Assert.Equal("None written", row.Value);
        Assert.Equal(SheetValueSource.Written, row.Source);
    }

    [Fact]
    public void AFilmThatFailedToReadHasTheFileSectionAloneAndItsFailure()
    {
        var failure = new FilmReadFailure(FilmReadFailureKind.Damaged, "core words");
        var entry = new FilmEntry(Path.Combine(Dir, "broken.mkv"), Dir, FilmReading.Failed(failure));

        FilmSheet sheet = FilmSheet.For(entry);

        Assert.Equal("broken", sheet.Heading);
        Assert.Null(sheet.Subheading);
        Assert.Same(failure, sheet.Failure);
        SheetSection file = Assert.Single(sheet.Sections);
        Assert.Equal("File", file.Title);
        Assert.Equal([("File name", "broken.mkv"), ("Folder", Dir)], file.Rows.Select(r => (r.Label, r.Value)).ToArray());
    }

    [Fact]
    public void AFilmThatReadHasNoFailure()
    {
        Assert.Null(FilmSheet.For(Entry(Description())).Failure);
    }
}
