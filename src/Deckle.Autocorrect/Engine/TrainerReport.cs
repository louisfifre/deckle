namespace Deckle.Autocorrect;

public sealed record TrainerReport(
    long Sentences,
    long Tokens,
    long AmbiguousSlotOccurrences,
    long KeptRows);
