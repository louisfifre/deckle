namespace Deckle.Projects;

public enum ActionButtonMode
{
    Run,
    ShowTerminal,
}

public sealed record PinnedCardState(RunLine Line, ActionButtonMode Button, bool ButtonEnabled);

public sealed record HeaderActionState(string Label, ActionButtonMode Button, bool ButtonEnabled, RunLine? Line);

public static class ActionStates
{
    public static PinnedCardState ForCard(
        PinnedAction pin, ActionRun? running, ActionResult? last, bool menuGivesIt, bool canStart, DateTimeOffset now)
    {
        if (running is not null)
        {
            return running.Action == pin.Action
                ? new PinnedCardState(RunStateLine.Running(running, now), ActionButtonMode.ShowTerminal, ButtonEnabled: true)
                : new PinnedCardState(RunStateLine.Waiting(running.Label), ActionButtonMode.Run, ButtonEnabled: false);
        }

        if (!menuGivesIt)
            return new PinnedCardState(RunStateLine.Gone(), ActionButtonMode.Run, ButtonEnabled: false);

        return new PinnedCardState(RunStateLine.Idle(last, now), ActionButtonMode.Run, canStart);
    }

    public static HeaderActionState ForHeader(
        PinnedAction main, ActionRun? running, ActionResult? last, bool canStart, DateTimeOffset now)
    {
        if (running is not null && running.Action == main.Action)
        {
            return new HeaderActionState(
                main.Label, ActionButtonMode.ShowTerminal, ButtonEnabled: true, RunStateLine.Main(main.Label, last, running, now));
        }

        if (running is not null)
            return new HeaderActionState(main.Label, ActionButtonMode.Run, ButtonEnabled: false, RunStateLine.MainWaiting(main.Label, running.Label));

        return new HeaderActionState(main.Label, ActionButtonMode.Run, canStart, RunStateLine.Main(main.Label, last, running: null, now));
    }
}
