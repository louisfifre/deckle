using Deckle.Contributions;

namespace Deckle.Movies.App;

internal static class Composition
{
    public static IReadOnlyList<IContribution> All { get; } =
    [
        new MoviesContribution(),
    ];

    public static IReadOnlyList<ContributedWalk> Walks { get; } =
        [.. All.SelectMany(c => c.SelfCheckWalks)];
}
