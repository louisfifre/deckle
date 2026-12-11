using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Projects;

public sealed partial class DeckleProjectsSource
{
    public const int EvtActionRunStarted    = 30;
    public const int EvtActionRunEnded      = 31;
    public const int EvtActionRunNotStarted = 32;
    public const int EvtTerminalFallbackUsed = 33;
    public const int EvtActionRunClosedEarly = 34;
    public const int EvtActionRunStartFailed = 35;

    [Event(EvtActionRunStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "A project action started in a terminal")]
    public void ActionRunStarted(long run_id, string terminal, bool fallback)
    {
        if (IsEnabled()) WriteEvent(EvtActionRunStarted, run_id, terminal, fallback);
    }

    [Event(EvtActionRunEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "A project action ended")]
    public void ActionRunEnded(long run_id, string outcome, long exit_code, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtActionRunEnded, run_id, outcome, exit_code, elapsed_ms);
    }

    [Event(EvtActionRunNotStarted,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "A project action was not started\nreason={0}")]
    public void ActionRunNotStarted(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtActionRunNotStarted, reason);
    }

    [Event(EvtTerminalFallbackUsed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The chosen terminal could not be started; the system's console was used instead\nasked={0} | got={1}")]
    public void TerminalFallbackUsed(string asked, string got)
    {
        if (IsEnabled()) WriteEvent(EvtTerminalFallbackUsed, asked, got);
    }

    [Event(EvtActionRunStartFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A project action could not be started; the project is free again\nex_type={0}")]
    public void ActionRunStartFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtActionRunStartFailed, ex_type);
    }

    [Event(EvtActionRunClosedEarly,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A project action's terminal closed before the action reported an exit code\nrun_id={0} | elapsed_ms={1}")]
    public void ActionRunClosedEarly(long run_id, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtActionRunClosedEarly, run_id, elapsed_ms);
    }
}
