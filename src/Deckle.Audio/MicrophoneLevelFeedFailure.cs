namespace Deckle.Audio;

public enum MicrophoneProblem
{
    NotDetected,
    InUse,
    Unavailable,
    Ended,
    Faulted,
}

public readonly record struct MicrophoneLevelFeedFailure(
    MicrophoneProblem Problem, uint ErrorCode = 0, string ExceptionType = "")
{
    public string Cause => Problem switch
    {
        MicrophoneProblem.NotDetected => "not-detected",
        MicrophoneProblem.InUse       => "in-use",
        MicrophoneProblem.Unavailable => "unavailable",
        MicrophoneProblem.Ended       => "ended",
        _                             => "exception",
    };
}
