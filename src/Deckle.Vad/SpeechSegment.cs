namespace Deckle.Vad;

public readonly record struct SpeechSegment(int StartSample, int EndSample)
{
    public int LengthSamples => EndSample - StartSample;
}
