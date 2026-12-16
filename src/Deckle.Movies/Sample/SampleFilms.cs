using System.Text;

namespace Deckle.Movies;

public static class SampleFilms
{
    public const string HarbourLights = "Harbour Lights.mkv";
    public const string PaperMoonStation = @"Drama\Paper Moon Station.mkv";
    public const string NightTrain = @"Drama\night-train-1987.mkv";
    public const string SnowGarden = @"Animation\Snow Garden.mkv";
    public const string Broken = "broken.mkv";
    public const string NotAFilm = "readme.txt";

    public const int FilmCount = 5;
    public const int ReadableCount = 4;

    public static void Create(string root)
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        Directory.CreateDirectory(root);

        string At(string relative) => Path.Combine(root, relative);

        MatroskaSampleWriter.Write(At(HarbourLights), new SampleFilm("Harbour Lights", Seconds(1, 52, 10),
        [
            Video(1, "V_MPEG4/ISO/AVC", 1920, 1080),
            new SampleTrack(2, MatroskaSampleWriter.AudioTrackType, "A_DTS", Language: "fre", Default: true,
                Audio: new SampleAudio(48000, 6)),
            new SampleTrack(3, MatroskaSampleWriter.AudioTrackType, "A_AC3", Language: "eng", Default: false,
                Audio: new SampleAudio(48000, 6, SingleFloat: true)),
            new SampleTrack(4, MatroskaSampleWriter.SubtitleTrackType, "S_HDMV/PGS", Language: "fre", Forced: true),
            new SampleTrack(5, MatroskaSampleWriter.SubtitleTrackType, "S_HDMV/PGS", Language: "eng"),
        ]));

        MatroskaSampleWriter.Write(At(PaperMoonStation), new SampleFilm("Paper Moon Station", Seconds(2, 14, 3),
        [
            Video(1, "V_MPEGH/ISO/HEVC", 3840, 2160),
            new SampleTrack(2, MatroskaSampleWriter.AudioTrackType, "A_TRUEHD", Language: "eng", Default: true,
                Audio: new SampleAudio(48000, 8, BitDepth: 24)),
            new SampleTrack(3, MatroskaSampleWriter.SubtitleTrackType, "S_TEXT/UTF8", Language: "fre"),
        ]));

        MatroskaSampleWriter.Write(At(NightTrain), new SampleFilm(null, Seconds(1, 31, 40),
        [
            Video(1, "V_MPEG4/ISO/AVC", 1280, 720),
            new SampleTrack(2, MatroskaSampleWriter.AudioTrackType, "A_AAC", Audio: new SampleAudio()),
            new SampleTrack(3, MatroskaSampleWriter.SubtitleTrackType, "S_HDMV/PGS"),
        ]));

        MatroskaSampleWriter.Write(At(SnowGarden), new SampleFilm("Snow Garden", Seconds(0, 44, 12),
        [
            Video(1, "V_MS/VFW/FOURCC", 1440, 1080),
            new SampleTrack(2, MatroskaSampleWriter.AudioTrackType, "A_PCM/INT/LIT", Language: "fre",
                Audio: new SampleAudio(48000, 2, BitDepth: 16)),
        ]));

        File.WriteAllText(At(Broken), "not a film", Encoding.ASCII);
        File.WriteAllText(At(NotAFilm), "These samples are invented.", Encoding.ASCII);
    }

    private static double Seconds(int hours, int minutes, int seconds) => hours * 3600 + minutes * 60 + seconds;

    private static SampleTrack Video(ulong number, string codec, ulong width, ulong height) =>
        new(number, MatroskaSampleWriter.VideoTrackType, codec, Video: new SampleVideo(width, height));
}
