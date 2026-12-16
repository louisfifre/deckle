using Deckle.Contributions;

namespace Deckle.Folders.App;

internal static class Composition
{
    public static IReadOnlyList<IContribution> All { get; } =
    [
        new FoldersContribution(),
    ];

    public static IReadOnlyList<ContributedWalk> Walks { get; } =
        [.. All.SelectMany(c => c.SelfCheckWalks)];
}
