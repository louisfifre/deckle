using Deckle.Core;

namespace Deckle.Projects;

public sealed record ProjectEntry(
    string Id,
    string Path,
    string? Name,
    string? CategoryId,
    IReadOnlyList<PinnedAction> Pinned,
    ActionRef? Main,
    DateTimeOffset AddedAt)
{
    public string DisplayName => Name ?? FolderPaths.DisplayName(Path);

    public PinnedAction? MainAction => Main is null ? null : Pinned.FirstOrDefault(p => p.Action == Main);

    public bool IsPinned(ActionRef action) => Pinned.Any(p => p.Action == action);
}
