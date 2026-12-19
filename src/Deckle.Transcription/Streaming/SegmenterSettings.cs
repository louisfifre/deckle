namespace Deckle.Transcription;

public sealed class SegmenterSettings
{
    public const int MinCutSilenceMs     = 500;
    public const int MaxCutSilenceMs     = 2_000;
    public const int MinParagraphPauseMs = 3_000;
    public const int MaxParagraphPauseMs = 15_000;

    public int CutSilenceMs     { get; set; } = 1_000;
    public int ParagraphPauseMs { get; set; } = 5_000;

    internal int EffectiveCutSilenceMs => Math.Clamp(CutSilenceMs, MinCutSilenceMs, MaxCutSilenceMs);
    internal int EffectiveParagraphPauseMs => Math.Clamp(ParagraphPauseMs, MinParagraphPauseMs, MaxParagraphPauseMs);
}
