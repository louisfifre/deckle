namespace Deckle.Projects;

public sealed record ActionRun(
    long RunId,
    ActionRef Action,
    string Label,
    DateTimeOffset StartedAt,
    string Title,
    bool UsedFallback = false);

public enum RunOutcome
{
    Succeeded,

    Failed,

    Closed,

    NotStarted,
}

public sealed record ActionResult(
    RunOutcome Outcome, int? ExitCode, DateTimeOffset EndedAt, bool UsedFallback = false, string? TerminalTitle = null)
{
    public bool IsFailure => Outcome != RunOutcome.Succeeded;
}
