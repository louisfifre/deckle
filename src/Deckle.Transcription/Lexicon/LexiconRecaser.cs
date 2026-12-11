namespace Deckle.Transcription.Lexicon;

public sealed class LexiconRecaser
{
    private readonly string[] _terms;

    public LexiconRecaser(IEnumerable<string> terms)
    {
        ArgumentNullException.ThrowIfNull(terms);

        _terms = terms
            .Where(LexiconTerms.HasCapital)
            .OrderByDescending(t => t.Length)
            .ToArray();
    }

    public bool IsEmpty => _terms.Length == 0;

    public string Apply(string text)
    {
        if (_terms.Length == 0 || string.IsNullOrEmpty(text)) return text;

        char[]? buffer = null;
        foreach (string term in _terms)
        {
            ReadOnlySpan<char> current = buffer ?? text.AsSpan();
            int from = 0;
            while (from <= current.Length - term.Length)
            {
                int index = current[from..].IndexOf(term, StringComparison.OrdinalIgnoreCase);
                if (index < 0) break;
                index += from;

                if (IsWordBoundary(current, index - 1) && IsWordBoundary(current, index + term.Length)
                    && !current.Slice(index, term.Length).SequenceEqual(term))
                {
                    buffer ??= text.ToCharArray();
                    term.AsSpan().CopyTo(buffer.AsSpan(index));
                    current = buffer;
                }

                from = index + term.Length;
            }
        }

        return buffer is null ? text : new string(buffer);
    }

    private static bool IsWordBoundary(ReadOnlySpan<char> text, int index) =>
        index < 0 || index >= text.Length || !char.IsLetterOrDigit(text[index]);
}
