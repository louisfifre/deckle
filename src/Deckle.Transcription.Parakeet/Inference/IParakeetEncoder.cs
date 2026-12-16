namespace Deckle.Transcription.Parakeet;

internal interface IParakeetEncoder
{
    IReadOnlyList<ReadOnlyMemory<float>> Encode(ReadOnlySpan<float> samples);
}
