namespace Deckle.Autocorrect;

public sealed record LexicalDomain(string Id, string ResourceKey)
{
    public static IReadOnlyList<LexicalDomain> Shipped { get; } =
    [
        new LexicalDomain("computing", "AutocorrectDomain_Computing"),
    ];
}
