namespace Deckle.Autocorrect;

public sealed class MistouchFamilyCorrector
{
    public sealed record SpanRepair(
        string Previous, string OldSeparators, string NewSeparators, string Word, string Signature)
    {
        public string Original => Previous + OldSeparators + Word;
        public string Replacement => Previous + NewSeparators + Word;
    }

    private readonly IReadOnlyList<MistouchFamilyRecord> _families;
    private readonly Func<string, bool> _isWord;

    public MistouchFamilyCorrector(
        IReadOnlyList<MistouchFamilyRecord> families, Func<string, bool> isWord)
    {
        _families = families;
        _isWord = isWord;
    }

    public SpanRepair? Evaluate(WordCommit commit)
    {
        if (commit.Reopened) return null;
        string? previous = commit.PreviousWord;
        string separators = commit.PrecedingSeparators;
        if (previous is null || previous.Length == 0 || separators.Length == 0)
            return null;

        foreach (MistouchFamilyRecord family in _families)
        {
            SpanRepair? repair = family.Kind switch
            {
                MistouchFamilyKinds.BoundaryApostrophe =>
                    EvaluateApostrophe(family, previous, separators, commit.Word),
                MistouchFamilyKinds.BoundaryMissingSpace =>
                    EvaluateMissingSpace(family, previous, separators, commit.Word),
                _ => null,
            };
            if (repair is not null)
                return repair;
        }
        return null;
    }

    private SpanRepair? EvaluateApostrophe(
        MistouchFamilyRecord family, string previous, string separators, string word)
    {
        if (separators != ";") return null;
        if (!WordBoundaries.IsElisionPrefix(previous)) return null;
        if (!_isWord(word.ToLowerInvariant())) return null;
        return new SpanRepair(previous, ";", "'", word, family.Signature);
    }

    private SpanRepair? EvaluateMissingSpace(
        MistouchFamilyRecord family, string previous, string separators, string word)
    {
        if (family.Punctuation.Length == 0 || separators != family.Punctuation) return null;
        if (!_isWord(previous.ToLowerInvariant()) || !_isWord(word.ToLowerInvariant())) return null;
        return new SpanRepair(previous, separators, separators + " ", word, family.Signature);
    }
}
