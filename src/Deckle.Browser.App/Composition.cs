using Deckle.Contributions;

namespace Deckle.Browser.App;

internal static class Composition
{
    public static IReadOnlyList<IContribution> All { get; } =
    [
        new BrowserContribution(),
    ];

    public static IReadOnlyList<ContributedWalk> Walks { get; } =
        [.. All.SelectMany(c => c.SelfCheckWalks)];
}
