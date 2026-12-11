using Deckle.Contributions;

namespace Deckle.Projects.App;

internal static class Composition
{
    public static ProjectsContribution Projects { get; } = new();

    public static IReadOnlyList<IContribution> All { get; } =
    [
        Projects,
    ];

    public static IReadOnlyList<ContributedWalk> Walks { get; } =
        [.. All.SelectMany(c => c.SelfCheckWalks)];
}
