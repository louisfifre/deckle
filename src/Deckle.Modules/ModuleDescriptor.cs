namespace Deckle.Modules;

public sealed record ModuleDescriptor
{
    public required string Id { get; init; }

    public required string Glyph { get; init; }

    public IReadOnlyList<string> DependsOn { get; init; } = [];

    public bool DefaultSelected { get; init; }

    public int Order { get; init; }
}
