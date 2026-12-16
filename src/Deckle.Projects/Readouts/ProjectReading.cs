namespace Deckle.Projects;

public enum FolderState
{
    Present,

    Missing,
}

public enum RepositoryState
{
    Repository,

    NotARepository,

    Unreadable,
}

public sealed record ProjectReading(
    FolderState Folder,
    RepositoryState Git,
    VersionReading Version,
    int? UncommittedFiles,
    GitRemote? Remote,
    bool HasScriptMenu,
    DateTimeOffset ReadAt,
    bool GitNotInstalled = false)
{
    public bool IsGitRepository => Git == RepositoryState.Repository;

    public static ProjectReading Missing(DateTimeOffset readAt) =>
        new(FolderState.Missing, RepositoryState.Unreadable, VersionReading.None, null, null, false, readAt);
}
