namespace Deckle.Audio;

public enum MicErrorKind
{
    None,
    NotDetected,
    InUse,
    Unavailable,
}

public readonly record struct ProbeResult(bool Ok, MicErrorKind Kind, uint ErrorCode, string? Stage = null);
