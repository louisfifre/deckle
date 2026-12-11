using Deckle.Browser.Views;
using Deckle.Contributions;
using Deckle.Modules;

namespace Deckle.Browser.App;

internal sealed class BrowserContribution : IContribution
{
    public string Id => "browser";

    public ModuleDescriptor? Descriptor => null;

    public IReadOnlyList<ContributedWindow> Windows { get; } =
    [
        new ContributedWindow
        {
            Name = "browser",
            Create = () => new BrowserWindow(),
            Show = window => ((BrowserWindow)window).ShowAndActivate(),
        },
    ];

    public IReadOnlyList<ContributedWalk> SelfCheckWalks { get; } =
    [
        new ContributedWalk
        {
            WindowName = "browser",
            Views = BrowserSelfCheck.Slugs,
            Run = context => BrowserSelfCheck.WalkAsync(BrowserWalkContext.From(context)),
        },
    ];

    public void Compose(IContributionContext context)
    {
    }
}
