using System.Text;
using System.Text.Json.Serialization;

namespace Deckle.Autocorrect;

public sealed class AutocorrectSettings : IJsonOnDeserialized
{
    public bool Enabled { get; set; } = true;

    public bool ParagraphCorrection { get; set; } = true;

    public Dictionary<string, bool> Apps { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, bool> DomainPacks { get; set; } = new(StringComparer.Ordinal);

    public List<string> ExcludedWords { get; set; } = new();

    public static AutocorrectSettings CreateDefault(IReadOnlySet<string> systemLanguages)
    {
        return new AutocorrectSettings { Enabled = systemLanguages.Contains("fr") };
    }

    public bool IsEnabledFor(string processName)
        => processName.Length > 0
        && Apps.TryGetValue(processName, out bool on) && on;

    public void OnDeserialized()
    {
        Apps = new Dictionary<string, bool>(Apps, StringComparer.OrdinalIgnoreCase);

        ExcludedWords = ExcludedWords
            .Select(NormalizeExcludedWord)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    public static string? NormalizeExcludedWord(string? word)
    {
        string trimmed = word?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed.Any(char.IsWhiteSpace))
            return null;
        return trimmed.ToLowerInvariant().Normalize(NormalizationForm.FormC);
    }

    public static Dictionary<string, bool> WithDecision(
        IReadOnlyDictionary<string, bool> apps, string process, bool enabled) =>
        new(apps, StringComparer.OrdinalIgnoreCase) { [process] = enabled };

    public static Dictionary<string, bool> WithDomainPack(
        IReadOnlyDictionary<string, bool> packs, string packId, bool active) =>
        new(packs, StringComparer.Ordinal) { [packId] = active };

    public static List<string> WithExclusion(IReadOnlyList<string> excluded, string word) =>
        excluded.Contains(word, StringComparer.Ordinal)
            ? new List<string>(excluded)
            : excluded.Append(word).OrderBy(w => w, StringComparer.Ordinal).ToList();

    public static List<string> WithoutExclusion(IReadOnlyList<string> excluded, string word) =>
        excluded.Where(w => !string.Equals(w, word, StringComparison.Ordinal)).ToList();

    public static Dictionary<string, bool> WithoutDecision(
        IReadOnlyDictionary<string, bool> apps, string process)
    {
        var next = new Dictionary<string, bool>(apps, StringComparer.OrdinalIgnoreCase);
        next.Remove(process);
        return next;
    }
}
