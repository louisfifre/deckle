namespace Deckle.Llm.Rewrite;

public static class GateLexicon
{
    static readonly HashSet<string> _functionWords = new(StringComparer.Ordinal)
    {
        "le", "la", "les", "un", "une", "des", "du", "au", "aux",
        "l", "d", "j", "s", "n", "m", "t", "c", "qu", "jusqu",
        "a", "de", "dans", "par", "pour", "en", "sur", "sous", "avec",
        "sans", "chez", "entre", "vers", "depuis", "pendant", "apres",
        "avant", "des",
        "et", "ou", "mais", "donc", "or", "ni", "car", "que", "qui",
        "si", "comme", "quand", "lorsque", "puisque", "parce",
        "je", "tu", "il", "elle", "on", "nous", "vous", "ils", "elles",
        "se", "ce", "cette", "ces", "cet", "cela", "ca", "y",
        "me", "te", "lui", "leur", "moi", "toi", "soi", "dont",
        "ne", "pas",
    };

    static readonly HashSet<string> _fillers = new(StringComparer.Ordinal)
    {
        "euh", "heu", "hum", "hem", "bah", "ben", "hein", "bref",
    };

    static readonly string[][] _fillerPhrases =
    {
        new[] { "du", "coup" },
        new[] { "en", "fait" },
        new[] { "en", "gros" },
        new[] { "tu", "vois" },
        new[] { "je", "veux", "dire" },
        new[] { "on", "va", "dire" },
        new[] { "comment", "dire" },
    };

    static readonly HashSet<char> _insertablePunctuation = new()
    {
        '.', ',', ';', ':', '!', '?', '…',
        '\'', '’', '"', '«', '»', '(', ')',
        '-', '—', '–',
    };

    public static bool IsInsertablePunctuation(string text)
        => text.Length > 0 && _insertablePunctuation.Contains(text[0]);

    public static bool IsFunctionWord(string normalized) => _functionWords.Contains(normalized);

    public static bool IsFiller(string normalized) => _fillers.Contains(normalized);

    public static int MaxFillerPhraseLength { get; } = ComputeMaxPhraseLength();

    public static bool IsFillerPhrase(ReadOnlySpan<GateToken> tokens)
    {
        foreach (var phrase in _fillerPhrases)
        {
            if (phrase.Length != tokens.Length) continue;
            bool all = true;
            for (int k = 0; k < phrase.Length; k++)
            {
                if (!string.Equals(phrase[k], tokens[k].Normalized, StringComparison.Ordinal))
                {
                    all = false;
                    break;
                }
            }
            if (all) return true;
        }
        return false;
    }

    static int ComputeMaxPhraseLength()
    {
        int max = 1;
        foreach (var phrase in _fillerPhrases)
            if (phrase.Length > max) max = phrase.Length;
        return max;
    }
}
