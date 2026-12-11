namespace Deckle.Contributions;

public sealed record ContributedWalk
{
    public required string WindowName { get; init; }

    public IReadOnlyList<string> Views { get; init; } = [];

    public bool ShowsViewsAtRun { get; init; }

    public bool HasViews => ShowsViewsAtRun || Views.Count > 0;

    public required Func<IContributionWalkContext, Task> Run { get; init; }
}

public interface IContributionWalkContext
{
    string OutputFolder { get; }

    string? TargetView { get; }

    void Step(string state);
}
