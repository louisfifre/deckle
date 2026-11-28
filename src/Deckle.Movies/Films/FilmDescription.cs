namespace Deckle.Movies;

// What a film's file declares in its head. Nullable where the file may write
// nothing.
public sealed record FilmDescription(
    string? Title,
    double? DurationSeconds,
    string? MuxingApp,
    string? WritingApp,
    IReadOnlyList<FilmTrack> Tracks);

// One track of the file. Language, IsDefault, IsForced and the audio values
// that come in pairs carry what the format applies: a track that writes no
// language reads "eng", one that writes no default flag is default. The
// Written* beside each is the file's own value, null when it wrote none, so a
// sheet can tell what the file says from what the format fills in, and a later
// correction knows what the file actually holds.
public sealed record FilmTrack(
    ulong Number,
    FilmTrackKind Kind,
    ulong KindCode,
    string CodecId,
    string? Name,
    string Language,
    string? WrittenLanguage,
    bool IsDefault,
    bool? WrittenDefault,
    bool IsForced,
    bool? WrittenForced,
    VideoSettings? Video,
    AudioSettings? Audio);

public sealed record VideoSettings(ulong PixelWidth, ulong PixelHeight);

public sealed record AudioSettings(
    ulong Channels,
    ulong? WrittenChannels,
    double SamplingFrequency,
    double? WrittenSamplingFrequency,
    double? OutputSamplingFrequency,
    double PlayedSamplingFrequency,
    ulong? BitDepth);

public enum FilmTrackKind
{
    Video,
    Audio,
    Subtitle,
    Other,
}
