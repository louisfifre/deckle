using Xunit;

namespace Deckle.Movies.Tests;

// The native core on files the test writes: the sample films, read through the
// same door the app uses.
[Trait("Category", "integration")]
public sealed class FilmReaderTests : IDisposable
{
    private readonly ScratchFolder _scratch = new();

    public FilmReaderTests() => SampleFilms.Create(_scratch.Path);

    public void Dispose() => _scratch.Dispose();

    private FilmDescription Read(string sample)
    {
        FilmReading reading = FilmReader.Read(Path.Combine(_scratch.Path, sample));
        Assert.True(reading.Succeeded, reading.Failure?.Message);
        return reading.Description!;
    }

    [Fact]
    public void HarbourLightsDeclaresItsTitleDurationAndFiveTracks()
    {
        FilmDescription film = Read(SampleFilms.HarbourLights);

        Assert.Equal("Harbour Lights", film.Title);
        Assert.Equal(6730, film.DurationSeconds!.Value, 0.001);
        Assert.Equal("Deckle sample", film.MuxingApp);
        Assert.Equal("Deckle sample", film.WritingApp);
        Assert.Equal(5, film.Tracks.Count);

        FilmTrack video = film.Tracks[0];
        Assert.Equal(FilmTrackKind.Video, video.Kind);
        Assert.Equal("V_MPEG4/ISO/AVC", video.CodecId);
        Assert.Equal(new VideoSettings(1920, 1080), video.Video);

        FilmTrack dts = film.Tracks[1];
        Assert.Equal(FilmTrackKind.Audio, dts.Kind);
        Assert.Equal("A_DTS", dts.CodecId);
        Assert.Equal("fre", dts.Language);
        Assert.True(dts.IsDefault);
        Assert.Equal(6UL, dts.Audio!.Channels);
        Assert.Equal(48000, dts.Audio.SamplingFrequency);

        FilmTrack ac3 = film.Tracks[2];
        Assert.Equal("eng", ac3.Language);
        Assert.False(ac3.IsDefault);
        Assert.False(ac3.WrittenDefault);
        Assert.Equal(6UL, ac3.Audio!.WrittenChannels);
        Assert.Equal(48000, ac3.Audio.WrittenSamplingFrequency);

        FilmTrack forced = film.Tracks[3];
        Assert.Equal(FilmTrackKind.Subtitle, forced.Kind);
        Assert.Equal("fre", forced.Language);
        Assert.True(forced.IsForced);

        FilmTrack plain = film.Tracks[4];
        Assert.Equal("eng", plain.Language);
        Assert.False(plain.IsForced);
    }

    [Fact]
    public void PaperMoonStationDeclaresItsHevcPictureAndTrueHdSound()
    {
        FilmDescription film = Read(SampleFilms.PaperMoonStation);

        Assert.Equal("Paper Moon Station", film.Title);
        Assert.Equal(8043, film.DurationSeconds!.Value, 0.001);
        Assert.Equal(3, film.Tracks.Count);
        Assert.Equal("V_MPEGH/ISO/HEVC", film.Tracks[0].CodecId);
        Assert.Equal(new VideoSettings(3840, 2160), film.Tracks[0].Video);

        FilmTrack audio = film.Tracks[1];
        Assert.Equal("A_TRUEHD", audio.CodecId);
        Assert.Equal("eng", audio.Language);
        Assert.True(audio.IsDefault);
        Assert.Equal(8UL, audio.Audio!.Channels);
        Assert.Equal(48000, audio.Audio.SamplingFrequency);
        Assert.Equal(24UL, audio.Audio.BitDepth);

        Assert.Equal("S_TEXT/UTF8", film.Tracks[2].CodecId);
        Assert.Equal("fre", film.Tracks[2].Language);
    }

    [Fact]
    public void NightTrainWritesNothingForItsAudioSoTheFormatFillsItIn()
    {
        FilmDescription film = Read(SampleFilms.NightTrain);

        Assert.Null(film.Title);
        Assert.Equal(5500, film.DurationSeconds!.Value, 0.001);
        Assert.Equal(3, film.Tracks.Count);
        Assert.Equal(new VideoSettings(1280, 720), film.Tracks[0].Video);

        FilmTrack audio = film.Tracks[1];
        Assert.Equal("A_AAC", audio.CodecId);
        Assert.Null(audio.WrittenLanguage);
        Assert.Equal("eng", audio.Language);
        Assert.Null(audio.WrittenDefault);
        Assert.True(audio.IsDefault);
        Assert.Null(audio.Audio!.WrittenChannels);
        Assert.Equal(1UL, audio.Audio.Channels);
        Assert.Null(audio.Audio.WrittenSamplingFrequency);
        Assert.Equal(8000, audio.Audio.SamplingFrequency);

        FilmTrack subtitle = film.Tracks[2];
        Assert.Equal("S_HDMV/PGS", subtitle.CodecId);
        Assert.Null(subtitle.WrittenLanguage);
        Assert.Equal("eng", subtitle.Language);
    }

    [Fact]
    public void SnowGardenDeclaresUncompressedSound()
    {
        FilmDescription film = Read(SampleFilms.SnowGarden);

        Assert.Equal("Snow Garden", film.Title);
        Assert.Equal(2652, film.DurationSeconds!.Value, 0.001);
        Assert.Equal(new VideoSettings(1440, 1080), film.Tracks[0].Video);
        Assert.Equal("V_MS/VFW/FOURCC", film.Tracks[0].CodecId);

        FilmTrack audio = film.Tracks[1];
        Assert.Equal("A_PCM/INT/LIT", audio.CodecId);
        Assert.Equal("fre", audio.Language);
        Assert.Equal(2UL, audio.Audio!.Channels);
        Assert.Equal(48000, audio.Audio.SamplingFrequency);
        Assert.Equal(16UL, audio.Audio.BitDepth);
    }

    [Fact]
    public void ABrokenFileAnswersNotMatroskaWithoutThrowing()
    {
        FilmReading reading = FilmReader.Read(Path.Combine(_scratch.Path, SampleFilms.Broken));

        Assert.False(reading.Succeeded);
        Assert.Equal(FilmReadFailureKind.NotMatroska, reading.Failure!.Kind);
    }

    [Fact]
    public void AMissingPathAnswersUnreadable()
    {
        FilmReading reading = FilmReader.Read(Path.Combine(_scratch.Path, "absent.mkv"));

        Assert.False(reading.Succeeded);
        Assert.Equal(FilmReadFailureKind.Unreadable, reading.Failure!.Kind);
    }
}
