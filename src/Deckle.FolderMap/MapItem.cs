namespace Deckle.FolderMap;

public enum MapLoading
{
    NotLoaded,

    OnDemand,

    AtSessionStart,
}

[Flags]
public enum MapReaders
{
    None = 0,
    ClaudeCode = 1,
    Codex = 2,
    GitHubCopilot = 4,
    GeminiCli = 8,
    Cursor = 16,
}

public sealed record MapItem
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required MapItemKind Kind { get; init; }

    public required string Path { get; init; }

    public required string RelativePath { get; init; }

    public int? DeclaredAtLine { get; init; }

    public int? Lines { get; init; }

    public int? EstimatedTokens { get; init; }

    public required DateTime Modified { get; init; }

    public long? Size { get; init; }

    public required MapLoading Loading { get; init; }

    public MapReaders ReadAtStartBy { get; init; }

    public int? EstimatedStartupTokens { get; init; }

    public string? Summary { get; init; }

    public MapHeader? Header { get; init; }

    public bool IsAlwaysRead => Loading == MapLoading.AtSessionStart;

    public MapFileFamily Family => MapFileFamilies.Of(Path);
}
