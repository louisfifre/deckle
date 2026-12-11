using Deckle.Contributions;
using Deckle.Core;
using Deckle.Modules;
using Deckle.Movies.Views;

namespace Deckle.Movies.App;

internal sealed class MoviesContribution : IContribution
{
    internal const string ModuleId = "movies";

    public string Id => ModuleId;

    public ModuleDescriptor? Descriptor => null;

    public IReadOnlyList<ContributedWindow> Windows { get; } =
    [
        new ContributedWindow
        {
            Name = "movies",
            Create = () => new MoviesWindow(AppPaths.GetModuleDirectory(ModuleId)),
            Show = window => ((MoviesWindow)window).ShowAndActivate(),
        },
    ];

    public IReadOnlyList<ContributedWalk> SelfCheckWalks { get; } =
    [
        new ContributedWalk
        {
            WindowName = "movies",
            ShowsViewsAtRun = true,
            Run = context => MoviesSelfCheck.RunMoviesWalkAsync(MoviesWalkContext.From(context)),
        },
    ];

    public void Compose(IContributionContext context)
    {
    }
}
