using Deckle.Core;

namespace Deckle.Folders;

public sealed record AddedFolder(
    string Path, DateTimeOffset AddedAt, IconChoice Icon = default, string? Tool = null, string? GroupId = null)
{
    public string Name => FolderPaths.DisplayName(Path);
}
