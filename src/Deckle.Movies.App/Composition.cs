using Deckle.Contributions;

namespace Deckle.Movies.App;

// The one place that says which modules this executable carries
// (Deckle.Contributions): Deckle Movies carries Deckle Movies, and nothing else.
internal static class Composition
{
    public static IReadOnlyList<IContribution> All { get; } =
    [
        new MoviesContribution(),
    ];

    // The walks of the composition, as the host lists them: read by the
    // self-check target, which parses before any window or host exists.
    public static IReadOnlyList<ContributedWalk> Walks { get; } =
        [.. All.SelectMany(c => c.SelfCheckWalks)];
}
