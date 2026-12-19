namespace Deckle.Vad;

public readonly record struct SpeechTrimResult(
    float[] Samples,
    int SpeechSegments,
    int FirstSpeechSample = 0,
    int LastSpeechSample = 0);
