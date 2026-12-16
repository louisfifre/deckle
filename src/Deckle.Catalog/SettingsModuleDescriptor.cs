namespace Deckle.Catalog;

public enum SettingsNavTier
{
    Header,
    Main,
    Footer,
}

public sealed record SettingsModuleDescriptor
{
    public required string Id { get; init; }

    public required string PageTag { get; init; }

    public required string OwningAssembly { get; init; }

    public string LabelKey { get; init; } = "SettingsModuleNavLabel";

    public required string Glyph { get; init; }

    public SettingsNavTier Tier { get; init; } = SettingsNavTier.Main;

    public int Order { get; init; }

    public string? ParentId { get; init; }
}
