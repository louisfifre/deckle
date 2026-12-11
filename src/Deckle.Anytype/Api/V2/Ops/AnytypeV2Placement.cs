using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed record AnytypeV2Placement
{
    private readonly string? _after;
    private readonly string? _before;
    private readonly string? _inside;
    private readonly string? _position;

    private AnytypeV2Placement(string? after, string? before, string? inside, string? position)
    {
        _after = after;
        _before = before;
        _inside = inside;
        _position = position;
    }

    public static AnytypeV2Placement Start { get; } = new(null, null, null, "first");

    public static AnytypeV2Placement End { get; } = new(null, null, null, "last");

    public static AnytypeV2Placement After(string reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        return new(reference, null, null, null);
    }

    public static AnytypeV2Placement Before(string reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        return new(null, reference, null, null);
    }

    public static AnytypeV2Placement Inside(string container, bool atStart = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(container);
        return new(null, null, container, atStart ? "first" : null);
    }

    internal bool IsDocumentLevel => _after is null && _before is null && _inside is null;

    internal bool IsInside => _inside is not null;

    internal void WriteTo(JsonObject op)
    {
        if (_after is not null) op["after"] = _after;
        if (_before is not null) op["before"] = _before;
        if (_inside is not null) op["inside"] = _inside;
        if (_position is not null) op["position"] = _position;
    }
}
