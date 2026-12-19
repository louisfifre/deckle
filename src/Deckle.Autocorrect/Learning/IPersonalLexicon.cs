namespace Deckle.Autocorrect;

public interface IPersonalLexicon
{
    bool IsAdopted(string word);
    bool IsSuppressed(string original, string replacement);
    IReadOnlyCollection<string> AdoptedWords { get; }
}
