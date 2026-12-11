namespace Deckle.FolderMap;

public enum MapSkipReason
{
    VersionControl,

    Dependencies,

    BuildOutput,

    LinkedFolder,

    Unreadable,

    TooLarge,

    EntryLimit,
}

public sealed record MapSkip(string RelativePath, MapSkipReason Reason);

// Claude Code skips a CLAUDE.md over 4 MiB and loads none of it (code.claude.com/docs/en/memory)
public sealed record MapLimits(int MaxEntries = 200_000, long MaxFileBytes = 4L * 1024 * 1024)
{
    public static MapLimits Default { get; } = new();
}
