using Xunit;

namespace Deckle.Movies.Tests;

[Trait("Category", "unit")]
public sealed class FilmSummaryTests
{
    private static FilmTrack Track(FilmTrackKind kind, string language = "eng", VideoSettings? video = null) =>
        new(1, kind, 0, "X", null, language, null, true, null, false, null, video, null);

    private static FilmDescription Film(string? title = null, params FilmTrack[] tracks) =>
        new(title, null, null, null, tracks);

    private static FilmEntry Entry(string path, FilmDescription? description) =>
        new(path, Path.GetDirectoryName(path)!,
            description is null
                ? FilmReading.Failed(new FilmReadFailure(FilmReadFailureKind.NotMatroska, "no"))
                : FilmReading.Read(description));

    [Fact]
    public void DisplayNameIsTheTitleTheFileWrites()
    {
        Assert.Equal("Harbour Lights", FilmSummary.DisplayName(Entry(@"C:\Code\films\x.mkv", Film("Harbour Lights"))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DisplayNameFallsBackToTheFileNameWithoutExtensionWhenTheTitleIsBlank(string? title)
    {
        Assert.Equal("night-train-1987", FilmSummary.DisplayName(Entry(@"C:\Code\films\night-train-1987.mkv", Film(title))));
    }

    [Fact]
    public void DisplayNameOfAnUnreadableFilmIsItsFileNameWithoutExtension()
    {
        Assert.Equal("broken", FilmSummary.DisplayName(Entry(@"C:\Code\films\broken.mkv", null)));
    }

    [Theory]
    [InlineData(7103.0, "1:58:23")]
    [InlineData(2707.0, "0:45:07")]
    [InlineData(0.0, "0:00:00")]
    [InlineData(59.4, "0:00:59")]
    [InlineData(59.5, "0:01:00")]
    [InlineData(3599.6, "1:00:00")]
    [InlineData(6730.0, "1:52:10")]
    [InlineData(36000.0, "10:00:00")]
    [InlineData(360000.0, "100:00:00")]
    public void DurationHasTheFormOfExplorersLengthColumn(double seconds, string expected)
    {
        Assert.Equal(expected, FilmSummary.Duration(seconds));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1.0)]
    [InlineData(-0.4)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void DurationIsNullWhenThereIsNoLengthOfTime(double? seconds)
    {
        Assert.Null(FilmSummary.Duration(seconds));
    }

    [Fact]
    public void ImageSizeComesFromTheFirstVideoTrack()
    {
        FilmDescription film = Film(null,
            Track(FilmTrackKind.Audio),
            Track(FilmTrackKind.Video, video: new VideoSettings(1920, 1080)),
            Track(FilmTrackKind.Video, video: new VideoSettings(640, 480)));

        Assert.Equal("1920 \u00D7 1080", FilmSummary.ImageSize(film));
    }

    [Fact]
    public void ImageSizeIsNullWithoutAVideoTrack()
    {
        Assert.Null(FilmSummary.ImageSize(Film(null, Track(FilmTrackKind.Audio))));
        Assert.Null(FilmSummary.ImageSize(Film()));
    }

    [Fact]
    public void TrackLanguagesListEachOnceInFileOrder()
    {
        FilmDescription film = Film(null,
            Track(FilmTrackKind.Audio, "fre"),
            Track(FilmTrackKind.Subtitle, "jpn"),
            Track(FilmTrackKind.Audio, "eng"),
            Track(FilmTrackKind.Audio, "fre"));

        Assert.Equal("fre, eng", FilmSummary.TrackLanguages(film, FilmTrackKind.Audio));
        Assert.Equal("jpn", FilmSummary.TrackLanguages(film, FilmTrackKind.Subtitle));
    }

    [Fact]
    public void TrackLanguagesIsEmptyWhenThereIsNoTrackOfThatKind()
    {
        Assert.Equal("", FilmSummary.TrackLanguages(Film(null, Track(FilmTrackKind.Audio)), FilmTrackKind.Subtitle));
        Assert.Equal("", FilmSummary.TrackLanguages(Film(), FilmTrackKind.Audio));
    }
}

