using Deckle.Folders.Views;
using Deckle.Contributions;
using Deckle.Core;
using Deckle.Modules;

namespace Deckle.Folders.App;

internal sealed class FoldersContribution : IContribution
{
    internal const string ModuleId = "folders";

    public string Id => ModuleId;

    public ModuleDescriptor? Descriptor => null;

    public IReadOnlyList<ContributedWindow> Windows { get; } =
    [
        new ContributedWindow
        {
            Name = "folders",
            Create = () =>
            {
                ConfigurePhotoDescriptions();
                return new FoldersWindow(AppPaths.GetModuleDirectory(ModuleId));
            },
            Show = window => ((FoldersWindow)window).ShowAndActivate(),
            OnClosed = _ =>
            {
                int runs = FoldersToolCatalog.PhotoDescriptionRunsGoingOn;
                if (runs > 0) DeckleFoldersSource.Log.PhotoDescriptionRunsOutliveWindow(runs);
            },
        },
    ];

    public IReadOnlyList<ContributedWalk> SelfCheckWalks { get; } =
    [
        new ContributedWalk
        {
            WindowName = "folders",
            ShowsViewsAtRun = true,
            Run = context => FoldersSelfCheck.RunFoldersWalkAsync(FoldersWalkContext.From(context)),
        },
    ];

    public void Compose(IContributionContext context)
    {
    }

    private static void ConfigurePhotoDescriptions()
    {
        if (FoldersToolCatalog.PhotoDescriptionModel is not null) return;
        var model = LlmPhotoDescriptionModel.Create(AppPaths.GetModuleDirectory(ModuleId));
        FoldersToolCatalog.PhotoDescriptionModel = model;
        FoldersToolCatalog.PhotoDescriptionReadiness = model.Readiness;
    }
}
