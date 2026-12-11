namespace Deckle.Anytype;

public static class PmTerms
{
    public const string DisplayLanguage = "fr";

    public static IReadOnlyList<SpaceTerms> Languages { get; } =
        SpaceTerms.LoadAll(typeof(PmTerms).Assembly, "Deckle.Anytype.Terms.pm", DisplayLanguage);

    public static SpaceTerms Display => Languages[0];

    public static bool IsPropertyName(string propertyKey, string text) =>
        Languages.Any(t => string.Equals(t.TryPropertyName(propertyKey), text.Trim(), StringComparison.OrdinalIgnoreCase));

    public static bool IsOptionName(string propertyKey, string optionKey, string text) =>
        Languages.Any(t => string.Equals(t.TryOptionName(propertyKey, optionKey), text.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IEnumerable<string> OptionNames(string propertyKey, string optionKey) =>
        Languages.Select(t => t.TryOptionName(propertyKey, optionKey)).OfType<string>().Distinct(StringComparer.Ordinal);
}
