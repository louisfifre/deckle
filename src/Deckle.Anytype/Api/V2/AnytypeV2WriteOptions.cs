namespace Deckle.Anytype;

public sealed record AnytypeV2WriteOptions
{
    public string? IfMatch { get; init; }

    public string? IdempotencyKey { get; init; }

    public bool DryRun { get; init; }

    public bool FullIds { get; init; }

    public bool CreateMissingOptions { get; init; }

    internal IReadOnlyList<KeyValuePair<string, string>> ToQuery()
    {
        var query = new List<KeyValuePair<string, string>>();
        if (DryRun) query.Add(new("dry_run", "true"));
        if (FullIds) query.Add(new("ids", "full"));
        if (CreateMissingOptions) query.Add(new("create_missing_options", "true"));
        return query;
    }
}
