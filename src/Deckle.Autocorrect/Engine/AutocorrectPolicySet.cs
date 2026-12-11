namespace Deckle.Autocorrect;

public sealed record AutocorrectPolicySet(ICorrectionPolicy Policy)
{
    public static AutocorrectPolicySet Create(
        IFrequencyLexicon french,
        IFrequencyLexicon? english,
        AccentIndex accentIndex,
        IPairDisambiguator? context = null,
        IPersonalLexicon? personal = null,
        Func<string, IReadOnlyList<AccentVariant>>? personalVariants = null)
    {
        var diacritics = new DiacriticsRestorer(
            french, english, accentIndex, context: context, personal: personal,
            personalVariants: personalVariants);
        var typo = new ConservativeTypoCorrector(
            french, english, personal, accentIndex: accentIndex);

        return new AutocorrectPolicySet(new CompositeCorrectionPolicy(typo, diacritics));
    }
}