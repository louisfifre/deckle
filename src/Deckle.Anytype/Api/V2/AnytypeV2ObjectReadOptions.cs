namespace Deckle.Anytype;

[Flags]
public enum AnytypeV2ObjectParts
{
    Properties = 1,
    Blocks = 2,
}

public sealed record AnytypeV2ObjectReadOptions
{
    public bool Outline { get; init; }

    public string? Block { get; init; }

    public AnytypeV2ObjectParts? Parts { get; init; }

    public bool FullIds { get; init; }

    public bool Markdown { get; init; }

    internal IReadOnlyList<KeyValuePair<string, string>> ToQuery()
    {
        if (Outline && Block is not null)
            throw new ArgumentException("Outline and Block are mutually exclusive: ask for the outline or one subtree.");

        var query = new List<KeyValuePair<string, string>>();
        if (Outline) query.Add(new("outline", "true"));
        if (Block is not null) query.Add(new("block", Block));
        if (Parts is { } parts)
        {
            var names = new List<string>();
            if (parts.HasFlag(AnytypeV2ObjectParts.Properties)) names.Add("properties");
            if (parts.HasFlag(AnytypeV2ObjectParts.Blocks)) names.Add("blocks");
            if (names.Count > 0) query.Add(new("include", string.Join(",", names)));
        }
        if (FullIds) query.Add(new("ids", "full"));
        if (Markdown) query.Add(new("format", "md"));
        return query;
    }
}
