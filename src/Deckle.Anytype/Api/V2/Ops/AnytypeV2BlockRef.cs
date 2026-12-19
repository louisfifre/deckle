using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed record AnytypeV2BlockRef
{
    private readonly string? _id;
    private readonly string? _match;

    private AnytypeV2BlockRef(string? id, string? match)
    {
        _id = id;
        _match = match;
    }

    public static AnytypeV2BlockRef ById(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return new(id, null);
    }

    public static AnytypeV2BlockRef ByText(string match)
    {
        ArgumentException.ThrowIfNullOrEmpty(match);
        return new(null, match);
    }

    internal void WriteTo(JsonObject op)
    {
        if (_id is not null) op["id"] = _id;
        else op["match"] = _match;
    }
}
