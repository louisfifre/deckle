namespace Deckle.Autocorrect;

public enum CorrectionReason
{
    LexicalGate,
    ContextPair,
    FrequencyDominance,
    PersonalWord,
    TypoCorrection,
    Capitalization,
    ToyHotstring,
    MistouchFamily,
}

public sealed record CorrectionDecision(string Original, string Replacement, CorrectionReason Reason);

public interface ICorrectionPolicy
{
    CorrectionDecision? Evaluate(string word, IReadOnlyList<string> leftContext, CorrectionTrace? trace = null);
}
