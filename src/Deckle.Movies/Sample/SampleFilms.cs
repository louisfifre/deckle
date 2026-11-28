using System.Text;

namespace Deckle.Movies;

// Invented films for the tests and for the self-check of the app: none carries
// a real title. They are written as the head of a Matroska file, so the real
// reader reads them and the app shows what a library holds, including a file
// the core refuses and a track whose values the format fills in.
public static class SampleFilms
{
    public const string HarbourLights = "Harbour Lights.mkv";
    public const string PaperMoonStation = @"Drama\Paper Moon Station.mkv";
    public const string NightTrain = @"Drama\night-train-1987.mkv";
    public const string SnowGarden = @"Animation\Snow Garden.mkv";
    public const string Broken = "broken.mkv";
    public const string NotAFilm = "readme.txt";

    // Every .mkv, the broken one included.
    public const int FilmCount = 5;
    // The films the core reads.
    public const int ReadableCount = 4;

    // Creates the folder, or empties it and creates it again, then writes the
    // samples beneath it.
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
            // Single precision here, double elsewhere: both forms are read.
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

        // The audio and the subtitle write no language, no default flag, no
        // channels and no sampling frequency: the format fills each in.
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

        // A file the core refuses, and a file that is no film at all.
        File.WriteAllText(At(Broken), "not a film", Encoding.ASCII);
        File.WriteAllText(At(NotAFilm), "These samples are invented.", Encoding.ASCII);
    }

    private static double Seconds(int hours, int minutes, int seconds) => hours * 3600 + minutes * 60 + seconds;

    private static SampleTrack Video(ulong number, string codec, ulong width, ulong height) =>
        new(number, MatroskaSampleWriter.VideoTrackType, codec, Video: new SampleVideo(width, height));
}
