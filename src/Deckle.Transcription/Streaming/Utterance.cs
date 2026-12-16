namespace Deckle.Transcription;

public sealed record Utterance(
    float[] Samples,
    int Index,
    double StartSec,
    double EndSec,
    bool StartsParagraph);
