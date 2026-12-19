namespace Deckle.Projects;

public enum RunLineKind
{
    Neutral,
    Running,
    Success,
    Failure,
}

public sealed record RunLine(string Text, RunLineKind Kind, string? Note = null);

public static class RunStateLine
{
    public const string FallbackNote = "Windows Terminal was not found, so this ran in the Windows console.";

    public const string MenuNoLongerHasIt = "The script menu no longer has this action";

    public static RunLine Idle(ActionResult? last, DateTimeOffset now)
    {
        if (last is null) return new RunLine("Not run yet", RunLineKind.Neutral);

        string ago = ElapsedFormat.Ago(now - last.EndedAt);
        string? note = last.UsedFallback ? FallbackNote : null;
        return last.Outcome switch
        {
            RunOutcome.Succeeded => new RunLine($"Succeeded {ago} · exit code {last.ExitCode}", RunLineKind.Success, note),
            RunOutcome.Failed => new RunLine($"Failed {ago} · exit code {last.ExitCode}", RunLineKind.Failure, note),
            RunOutcome.Closed => new RunLine($"Closed {ago} before it ended", RunLineKind.Failure, note),
            _ => new RunLine("The terminal did not start", RunLineKind.Failure, note),
        };
    }

    public static RunLine Running(ActionRun run, DateTimeOffset now) =>
        new($"Running · {ElapsedFormat.Running(now - run.StartedAt)}", RunLineKind.Running, run.UsedFallback ? FallbackNote : null);

    public static RunLine Waiting(string runningLabel) => new($"Waits for {runningLabel} to end", RunLineKind.Neutral);

    public static RunLine MainWaiting(string label, string runningLabel) =>
        new($"{label} waits for {runningLabel} to end", RunLineKind.Neutral);

    public static RunLine Gone() => new(MenuNoLongerHasIt, RunLineKind.Neutral);

    public static RunLine? Main(string label, ActionResult? last, ActionRun? running, DateTimeOffset now)
    {
        if (running is not null)
            return new RunLine($"{label} running · {ElapsedFormat.Running(now - running.StartedAt)}", RunLineKind.Running,
                running.UsedFallback ? FallbackNote : null);
        if (last is null) return null;

        string ago = ElapsedFormat.Ago(now - last.EndedAt);
        string? note = last.UsedFallback ? FallbackNote : null;
        return last.Outcome switch
        {
            RunOutcome.Succeeded => new RunLine($"{label} succeeded {ago} · exit code {last.ExitCode}", RunLineKind.Success, note),
            RunOutcome.Failed => new RunLine($"{label} failed {ago} · exit code {last.ExitCode}", RunLineKind.Failure, note),
            RunOutcome.Closed => new RunLine($"{label} closed {ago} before it ended", RunLineKind.Failure, note),
            _ => new RunLine($"{label} did not start", RunLineKind.Failure, note),
        };
    }
}
