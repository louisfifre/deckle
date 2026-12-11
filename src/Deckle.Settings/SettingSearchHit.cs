using System.Collections.Generic;

namespace Deckle.Settings;

public sealed record SettingSearchHit
{
    public required string PageTag { get; init; }

    public required string PageGlyph { get; init; }

    public required string PageLabel { get; init; }

    public string OwningAssembly { get; init; } = "";

    public required string CardTag { get; init; }

    public required string Label { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<string> Keywords { get; init; } = [];
}
