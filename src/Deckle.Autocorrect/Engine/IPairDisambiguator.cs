using Deckle.Autocorrect;

namespace Deckle.Autocorrect;

public interface IPairDisambiguator
{
    string? Choose(
        IReadOnlyList<string> leftContext,
        IReadOnlyList<AccentVariant> candidates,
        StageTrace? trace = null);
}
