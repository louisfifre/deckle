namespace Deckle.Transcription.Parakeet.Segments;

internal readonly record struct DecodedToken(int Id, string Text, int Frame, float Probability);
