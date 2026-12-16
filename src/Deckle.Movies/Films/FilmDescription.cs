namespace Deckle.Movies;

public sealed record FilmDescription(
    string? Title,
    double? DurationSeconds,
    string? MuxingApp,
    string? WritingApp,
    IReadOnlyList<FilmTrack> Tracks);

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
