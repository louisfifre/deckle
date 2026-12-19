using Deckle.Contributions;
using Deckle.Hosting.SelfCheck;
using Deckle.Vision;

namespace Deckle.Projects.App;

internal sealed class ProjectsWalkContext(
    ContributionHost host,
    SelfCheckReport report,
    InterfaceCaptureRun run,
    string outputFolder,
    string? targetView,
    Action<string> step) : IContributionWalkContext
{
    public ContributionHost Host { get; } = host;
    public SelfCheckReport Report { get; } = report;
    public InterfaceCaptureRun Run { get; } = run;
    public string OutputFolder { get; } = outputFolder;
    public string? TargetView { get; } = targetView;

    public void Step(string state) => step(state);

    public static ProjectsWalkContext From(IContributionWalkContext context) =>
        (ProjectsWalkContext)context;
}
