using Deckle.Contributions;
using Deckle.Core;
using Deckle.Modules;
using Deckle.Projects.Views;

namespace Deckle.Projects.App;

internal sealed class ProjectsContribution : IContribution
{
    internal const string ModuleId = "projects";

    private ProjectsWorkspace? _workspace;

    public ProjectsContribution()
    {
        Windows =
        [
            new ContributedWindow
            {
                Name = "projects",
                Create = () => new ProjectsWindow(Workspace, new ProjectsHooks()),
                Show = window => ((ProjectsWindow)window).ShowAndActivate(),
            },
        ];
    }

    public string Id => ModuleId;

    public ModuleDescriptor? Descriptor => null;

    public IReadOnlyList<ContributedWindow> Windows { get; }

    public IReadOnlyList<ContributedWalk> SelfCheckWalks { get; } =
    [
        new ContributedWalk
        {
            WindowName = "projects",
            ShowsViewsAtRun = true,
            Run = context => ProjectsSelfCheck.RunProjectsWalkAsync(ProjectsWalkContext.From(context)),
        },
    ];

    internal Func<ProjectsWorkspace> CreateWorkspace { get; set; } =
        () => new ProjectsWorkspace(AppPaths.GetModuleDirectory(ModuleId));

    internal ProjectsWorkspace Workspace => _workspace ??= CreateWorkspace();

    internal int RunsGoingOn
    {
        get
        {
            if (_workspace is not { } workspace) return 0;
            return workspace.Store.Projects.Count(p => workspace.Board.ActiveRun(p.Id) is not null);
        }
    }

    internal void ReleaseWorkspace()
    {
        _workspace?.Dispose();
        _workspace = null;
    }

    public void Compose(IContributionContext context)
    {
    }
}
