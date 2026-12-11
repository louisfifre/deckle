namespace Deckle.Projects;

public sealed record VersionSource(string Label, string Value)
{
    public const string GitTagLabel = "Git tag";
}

public sealed record VersionReading(string? Tag, IReadOnlyList<VersionSource> Sources, int MoreSources = 0)
{
    public static VersionReading None { get; } = new(null, [], 0);

    public int Count => Sources.Count + MoreSources;

    public bool HasDifferingVersions => Sources.Select(s => s.Value).Distinct(StringComparer.Ordinal).Count() > 1;

    public bool ShowsCount => HasDifferingVersions;

    public bool ShowsDetail => HasDifferingVersions || (Tag is null && Sources.Count > 0);
}
