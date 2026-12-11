using Deckle.Contributions;

namespace Deckle.Mail.App;

internal static class Composition
{
    public static IReadOnlyList<IContribution> All { get; } =
    [
        new MailContribution(),
    ];

    public static IReadOnlyList<ContributedWalk> Walks { get; } =
        [.. All.SelectMany(c => c.SelfCheckWalks)];
}
