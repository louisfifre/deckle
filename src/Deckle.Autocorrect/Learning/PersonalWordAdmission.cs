namespace Deckle.Autocorrect;

public sealed class PersonalWordAdmission
{
    private const double FrenchCollisionFloorPerMillion = 1.0;

    private readonly IFrequencyLexicon _french;
    private readonly AccentIndex _accentIndex;
    private readonly IFrequencyLexicon? _protectedLiterals;

    public PersonalWordAdmission(
        IFrequencyLexicon french,
        AccentIndex accentIndex,
        IFrequencyLexicon? protectedLiterals = null)
    {
        _french = french;
        _accentIndex = accentIndex;
        _protectedLiterals = protectedLiterals;
    }

    public bool Allows(string word)
    {
        string lower = (word ?? string.Empty)
            .Trim()
            .ToLowerInvariant()
            .Normalize(System.Text.NormalizationForm.FormC);
        if (lower.Length == 0)
            return false;

        if (_french.Contains(lower))
            return true;

        if (_protectedLiterals?.Contains(lower) == true)
            return true;

        string folded = AccentFolding.Fold(lower);
        foreach (AccentVariant variant in _accentIndex.VariantsOf(folded))
            if (variant.FrequencyPerMillion >= FrenchCollisionFloorPerMillion)
                return false;
        return true;
    }
}
