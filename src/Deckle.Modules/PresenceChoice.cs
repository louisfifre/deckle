namespace Deckle.Modules;

public sealed record PresenceChoice(IReadOnlySet<string> Present, IReadOnlySet<string> Known)
{
    public bool Includes(string id) => Present.Contains(id) || !Known.Contains(id);

    public IReadOnlySet<string> Resolve(IEnumerable<string> catalogue)
    {
        var kept = new HashSet<string>(Present, StringComparer.Ordinal);
        foreach (string id in catalogue)
        {
            if (!Known.Contains(id)) kept.Add(id);
        }
        return kept;
    }
}
