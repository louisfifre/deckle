using Deckle.Contributions;
using Deckle.Core;
using Deckle.Modules;
using Deckle.Movies.Views;

namespace Deckle.Movies.App;

// The Deckle Movies window, the only window of its app: created on first use
// by the host's lazy path, placed where the person left it. Its data lives in
// the module's folder of this app's own data root (apps\movies\modules\movies).
internal sealed class MoviesContribution : IContribution
{
    // The module's data folder under the app's root, and the contribution's id.
    internal const string ModuleId = "movies";

    public string Id => ModuleId;

    // Not a module of a catalogue: this app has no module chooser.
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
        // Nothing to plant: the window reaches nothing outside itself.
    }
}
