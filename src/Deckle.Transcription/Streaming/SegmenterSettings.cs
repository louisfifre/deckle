namespace Deckle.Transcription;

// The two lengths that cut a dictation (specs/dictation/deckle-dictation.md,
// "They are never cut off"). Silero alone judges what is voice.
//
//   CutSilenceMs     — a silence this long after the last voice ends the
//                      utterance; its text joins the previous one with a space.
//   ParagraphPauseMs — when voice resumes after a pause this long, from the
//                      last voice of the previous utterance to the first voice
//                      of the next, the text starts a new paragraph.
//
// The two ranges are disjoint, so the paragraph is always longer than the cut.
// The segmenter clamps a hand-edited value into its range.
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
