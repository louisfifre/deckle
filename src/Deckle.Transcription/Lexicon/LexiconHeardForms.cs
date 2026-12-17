using System.Text.RegularExpressions;

namespace Deckle.Transcription.Lexicon;

public sealed class LexiconHeardForms
{
    private readonly Dictionary<string, string> _wordByForm = new(StringComparer.OrdinalIgnoreCase);
    private Regex? _pattern;

    public LexiconHeardForms(IEnumerable<string> terms, IReadOnlyDictionary<string, List<string>>? heardForms)
    {
        ArgumentNullException.ThrowIfNull(terms);
        if (heardForms is null) return;

        foreach (string word in terms)
        {
            if (!heardForms.TryGetValue(word, out List<string>? forms) || forms is null) continue;
            foreach (string form in LexiconTerms.Merge(forms))
                _wordByForm.TryAdd(form, word);
        }
    }

    public bool IsEmpty => _wordByForm.Count == 0;

    public IEnumerable<KeyValuePair<string, string>> Forms => _wordByForm;

    public string Apply(string text, out int replacements)
    {
        replacements = 0;
        if (IsEmpty || string.IsNullOrEmpty(text)) return text;

        int count = 0;
        string result = Pattern().Replace(text, match =>
        {
            if (!_wordByForm.TryGetValue(LexiconTerms.Clean(match.Value), out string? word)) return match.Value;
            if (!string.Equals(word, match.Value, StringComparison.Ordinal)) count++;
            return word;
        });
        replacements = count;
        return count == 0 ? text : result;
    }

    private Regex Pattern()
    {
        if (_pattern is not null) return _pattern;

        IEnumerable<string> alternatives = _wordByForm.Keys
            .OrderByDescending(f => f.Length)
            .Select(f => Regex.Escape(f).Replace("\\ ", "\\s+"));
        return _pattern = new Regex(
            $@"(?<![\p{{L}}\p{{N}}])(?:{string.Join('|', alternatives)})(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
