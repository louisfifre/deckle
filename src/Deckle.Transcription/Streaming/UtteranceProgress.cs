namespace Deckle.Transcription;

public readonly record struct UtteranceProgress(
    bool IsActive,
    bool IsPausing,
    int SilenceElapsedMs,
    int SilenceRequiredMs,
    int CompletedUtterances)
{
    public float Fraction => IsActive && IsPausing && SilenceRequiredMs > 0
        ? Math.Clamp((float)SilenceElapsedMs / SilenceRequiredMs, 0f, 1f)
        : 0f;
}
