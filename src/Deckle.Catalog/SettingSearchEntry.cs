namespace Deckle.Catalog;

public sealed record SettingSearchEntry
{
    public required string LabelKey { get; init; }

    public string? LiteralLabel { get; init; }

    public string? LiteralDescription { get; init; }

    public string[] Keywords { get; init; } = [];
}
