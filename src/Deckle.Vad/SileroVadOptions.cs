namespace Deckle.Vad;

public sealed record SileroVadOptions
{
    public float Threshold { get; init; } = 0.5f;

    public int MinSpeechDurationMs { get; init; } = 250;

    public int MinSilenceDurationMs { get; init; } = 100;

    public int SpeechPadMs { get; init; } = 30;

    public static SileroVadOptions Default { get; } = new();
}
