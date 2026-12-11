namespace Deckle.Audio;

public enum AudioFileDecodeStatus
{
    Decoded,
    FileNotFound,
    UnsupportedFormat,
    NoAudioTrack,
    ProtectedContent,
    ReadError,
}

public readonly record struct AudioFileDecodeResult(
    AudioFileDecodeStatus Status,
    ReadOnlyMemory<float> Pcm,
    double DurationSeconds);
