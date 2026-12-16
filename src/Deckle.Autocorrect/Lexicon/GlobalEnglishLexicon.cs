namespace Deckle.Autocorrect;

public sealed class GlobalEnglishLexicon : IFrequencyLexicon
{
    private const double OverlayFrequency = 1.0;

    private static readonly HashSet<string> TechnicalLiterals = new(StringComparer.Ordinal)
    {
        "api", "cli", "cpu", "def", "docs", "git", "github", "gpu", "json",
        "logs", "model", "push", "repo", "size", "telemetry", "ui", "ux",
    };

    private readonly IFrequencyLexicon? _generatedSeed;

    public GlobalEnglishLexicon(IFrequencyLexicon? generatedSeed) =>
        _generatedSeed = generatedSeed;

    public bool Contains(string lowerForm) =>
        TechnicalLiterals.Contains(lowerForm) || _generatedSeed?.Contains(lowerForm) == true;

    public double FrequencyOf(string lowerForm)
    {
        double generated = _generatedSeed?.FrequencyOf(lowerForm) ?? 0.0;
        return TechnicalLiterals.Contains(lowerForm)
            ? Math.Max(generated, OverlayFrequency)
            : generated;
    }
}
