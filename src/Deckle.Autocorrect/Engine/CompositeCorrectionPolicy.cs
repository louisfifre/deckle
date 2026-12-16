namespace Deckle.Autocorrect;

public sealed class CompositeCorrectionPolicy : ICorrectionPolicy
{
    private readonly ICorrectionPolicy[] _policies;

    public CompositeCorrectionPolicy(params ICorrectionPolicy[] policies) =>
        _policies = policies;

    public CorrectionDecision? Evaluate(string word, IReadOnlyList<string> leftContext, CorrectionTrace? trace = null)
    {
        foreach (ICorrectionPolicy policy in _policies)
        {
            CorrectionDecision? decision = policy.Evaluate(word, leftContext, trace);
            if (decision is not null)
                return decision;
        }
        return null;
    }
}
