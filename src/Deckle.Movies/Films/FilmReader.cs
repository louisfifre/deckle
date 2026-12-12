using System.Text.Json;

namespace Deckle.Movies;

// Reads what a film's file declares, through the playback core. Never throws
// for a bad file: every way a read can end is a FilmReading.
public static class FilmReader
{
    // The missing core is one incident, not one per film.
    private static int _coreMissingLogged;

    public static FilmReading Read(string path)
    {
        string json;
        try
        {
            json = PlaybackCore.DescribeFile(path);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            if (Interlocked.Exchange(ref _coreMissingLogged, 1) == 0)
                DeckleMoviesSource.Log.PlaybackCoreMissing(ex.GetType().Name);
            return Fail(FilmReadFailureKind.CoreMissing, "The playback core is not available.");
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.GetProperty("ok").GetBoolean())
                return FilmReading.Read(ReadDescription(root.GetProperty("description")));

            JsonElement error = root.GetProperty("error");
            return Fail(KindOf(error.GetProperty("kind").GetString()), error.GetProperty("message").GetString() ?? "");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            // An answer the core should never give: the shape drifted between the two sides.
            return Fail(FilmReadFailureKind.CoreFailed, "The playback core answered in a form this app does not read.");
        }
    }

    private static FilmReading Fail(FilmReadFailureKind kind, string message)
    {
        DeckleMoviesSource.Log.FilmReadFailed(kind.ToString());
        return FilmReading.Failed(new FilmReadFailure(kind, message));
    }

    private static FilmReadFailureKind KindOf(string? kind) => kind switch
    {
        "io" => FilmReadFailureKind.Unreadable,
        "not_matroska" => FilmReadFailureKind.NotMatroska,
        "malformed" => FilmReadFailureKind.Damaged,
        "tracks_not_found" => FilmReadFailureKind.NoTrackList,
        // bad_path, panic and a kind this build does not know.
        _ => FilmReadFailureKind.CoreFailed,
    };

    private static FilmDescription ReadDescription(JsonElement e) => new(
        Text(e, "title"),
        Double(e, "duration_seconds"),
        Text(e, "muxing_app"),
        Text(e, "writing_app"),
        [.. e.GetProperty("tracks").EnumerateArray().Select(ReadTrack)]);

    private static FilmTrack ReadTrack(JsonElement e)
    {
        ulong kindCode = e.GetProperty("kind_code").GetUInt64();
        return new FilmTrack(
            e.GetProperty("number").GetUInt64(),
            e.GetProperty("kind").GetString() switch
            {
                "video" => FilmTrackKind.Video,
                "audio" => FilmTrackKind.Audio,
                "subtitle" => FilmTrackKind.Subtitle,
                _ => FilmTrackKind.Other,
            },
            kindCode,
            e.GetProperty("codec_id").GetString() ?? "",
            Text(e, "name"),
            e.GetProperty("language").GetString() ?? "",
            Text(e, "written_language"),
            e.GetProperty("default").GetBoolean(),
            Bool(e, "written_default"),
            e.GetProperty("forced").GetBoolean(),
            Bool(e, "written_forced"),
            Object(e, "video") is { } video
                ? new VideoSettings(video.GetProperty("pixel_width").GetUInt64(), video.GetProperty("pixel_height").GetUInt64())
                : null,
            Object(e, "audio") is { } audio ? ReadAudio(audio) : null);
    }

    private static AudioSettings ReadAudio(JsonElement e) => new(
        e.GetProperty("channels").GetUInt64(),
        UInt(e, "written_channels"),
        e.GetProperty("sampling_frequency").GetDouble(),
        Double(e, "written_sampling_frequency"),
        Double(e, "output_sampling_frequency"),
        e.GetProperty("played_sampling_frequency").GetDouble(),
        UInt(e, "bit_depth"));

    // A property that is JSON null reads as null, as one that is absent does.
    private static JsonElement? Object(JsonElement e, string name) =>
        e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Object ? v : null;

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? Double(JsonElement e, string name) =>
        e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static ulong? UInt(JsonElement e, string name) =>
        e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetUInt64() : null;

    private static bool? Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out JsonElement v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
}
