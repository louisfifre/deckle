namespace Deckle.Autocorrect.Lab;

public readonly record struct SentenceRecord(
    string Typed, string Final, string History, string Closure = "sentence", string Timing = "");