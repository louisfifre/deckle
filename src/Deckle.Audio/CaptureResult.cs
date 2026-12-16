using Deckle.Audio;

namespace Deckle.Audio;

public enum CaptureOutcome
{
    Completed,
    CapHit,
    MicError,
    Cancelled,
}

public readonly record struct CaptureResult(
    float[] Pcm,
    CaptureOutcome Outcome,
    System.TimeSpan DrainDuration,
    uint ErrorCode);
