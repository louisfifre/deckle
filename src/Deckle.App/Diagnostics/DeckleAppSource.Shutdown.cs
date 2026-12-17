using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.App;

public sealed partial class DeckleAppSource
{
    [Event(EvtShutdownRequested,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Shutdown requested")]
    public void ShutdownRequested(string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtShutdownRequested, work_id);
    }

    [Event(EvtShutdownRequestIgnored,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A close request was ignored, because Deckle is already closing")]
    public void ShutdownRequestIgnored()
    {
        if (IsEnabled()) WriteEvent(EvtShutdownRequestIgnored);
    }

    [Event(EvtShutdownStepFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A shutdown step failed, and shutdown went on\nstep={0} | ex_type={1} | ex_message={2}")]
    public void ShutdownStepFailed(string step, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtShutdownStepFailed, step, ex_type, ex_message);
    }

    [Event(EvtRestartRequested,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Restart requested")]
    public void RestartRequested()
    {
        if (IsEnabled()) WriteEvent(EvtRestartRequested);
    }

    [Event(EvtRestartFromTrayRequested,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Restart from tray requested")]
    public void RestartFromTrayRequested()
    {
        if (IsEnabled()) WriteEvent(EvtRestartFromTrayRequested);
    }

    [Event(EvtRestartSpawnNewProcess,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "exe_path={0} | args={1}")]
    public void RestartSpawnNewProcess(string exe_path, string args)
    {
        if (IsEnabled()) WriteEvent(EvtRestartSpawnNewProcess, exe_path, args);
    }

    [Event(EvtPostBuildRestartRequested,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Post-build self-restart requested")]
    public void PostBuildRestartRequested()
    {
        if (IsEnabled()) WriteEvent(EvtPostBuildRestartRequested);
    }

    [Event(EvtPostBuildShellExecute,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "exe_path={0}")]
    public void PostBuildShellExecute(string exe_path)
    {
        if (IsEnabled()) WriteEvent(EvtPostBuildShellExecute, exe_path);
    }

    [Event(EvtRelaunchFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle could not relaunch itself and closes\nex_type={0} | ex_message={1}")]
    public void RelaunchFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtRelaunchFailed, ex_type, ex_message);
    }

    [Event(EvtRestartSpawnSkipped,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle closes without relaunching itself\nreason={0}")]
    public void RestartSpawnSkipped(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtRestartSpawnSkipped, reason);
    }

    [Event(EvtRestartSpawned,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle started its successor")]
    public void RestartSpawned(int child_pid)
    {
        if (IsEnabled()) WriteEvent(EvtRestartSpawned, child_pid);
    }

    [Event(EvtRestartSettingsFlushFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Settings could not be saved before the restart, so recent changes may be lost\nex_type={0} | ex_message={1}")]
    public void RestartSettingsFlushFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtRestartSettingsFlushFailed, ex_type, ex_message);
    }

    [Event(EvtResidentMutexAbandoned,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The previous run ended uncleanly")]
    public void ResidentMutexAbandoned()
    {
        if (IsEnabled()) WriteEvent(EvtResidentMutexAbandoned);
    }

    [Event(EvtPreviousRunEndedUncleanly,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The previous run did not end in an orderly way\nprevious_session={0} | previous_pid={1} | previous_started={2}")]
    public void PreviousRunEndedUncleanly(string previous_session, int previous_pid, string previous_started)
    {
        if (IsEnabled()) WriteEvent(EvtPreviousRunEndedUncleanly, previous_session, previous_pid, previous_started);
    }

    [Event(EvtSecondInstanceRejected,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A second Deckle was turned away")]
    public void SecondInstanceRejected(string noted_at, string fact)
    {
        if (IsEnabled()) WriteEvent(EvtSecondInstanceRejected, noted_at, fact);
    }

    [Event(EvtSecondInstancesRejected,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Second Deckle instances were turned away")]
    public void SecondInstancesRejected(int count, string first_at, string last_at)
    {
        if (IsEnabled()) WriteEvent(EvtSecondInstancesRejected, count, first_at, last_at);
    }
    [Event(EvtResidentMutexReleaseFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "ex_type={0} | ex_message={1}")]
    public void ResidentMutexReleaseFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtResidentMutexReleaseFailed, ex_type, ex_message);
    }

    [Event(EvtCleanupFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "component={0} | ex_type={1} | ex_message={2}")]
    public void CleanupFailed(string component, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtCleanupFailed, component, ex_type, ex_message);
    }
}
