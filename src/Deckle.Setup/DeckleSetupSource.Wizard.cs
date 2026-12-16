using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Setup;

public sealed partial class DeckleSetupSource
{
    [Event(EvtWindowOpened,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The setup window opened")]
    public void WindowOpened()
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtWindowOpened);
    }

    [Event(EvtWindowClosing,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The setup window is closing")]
    public void WindowClosing()
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtWindowClosing);
    }

    [Event(EvtWindowClosingDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "success={0}")]
    public void WindowClosingDetail(bool success)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtWindowClosingDetail, success);
    }

    [Event(EvtBestEffortFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "operation={0} | path={1} | ex_type={2} | ex_message={3}")]
    public void BestEffortFailedDetail(string operation, string path, string ex_type, string ex_message)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtBestEffortFailedDetail, operation, path, ex_type, ex_message);
    }

    [Event(EvtPredecessorWaitTimedOut,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The previous app was still running after the hand-off wait\npid={0} | timeout_ms={1}")]
    public void PredecessorWaitTimedOut(long pid, long timeout_ms)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtPredecessorWaitTimedOut, pid, timeout_ms);
    }

    [Event(EvtPredecessorWaitFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The wait for the previous app failed\npid={0} | ex_type={1} | hresult={2}")]
    public void PredecessorWaitFailed(int pid, string ex_type, int hresult)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtPredecessorWaitFailed, pid, ex_type, hresult);
    }

    [Event(EvtChildProcessLaunchedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "role={0} | pid={1} | exe={2}")]
    public void ChildProcessLaunchedDetail(string role, int pid, string exe)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtChildProcessLaunchedDetail, role, pid, exe);
    }

}
