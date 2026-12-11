namespace Deckle.Transcription.Parakeet;

internal readonly record struct AudioChunk(int Offset, int Length)
{
    public int End => Offset + Length;
}
