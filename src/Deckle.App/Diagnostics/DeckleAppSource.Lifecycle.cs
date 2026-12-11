using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.App;

public sealed partial class DeckleAppSource
{
    [Event(EvtAppStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle starting")]
    public void AppStarting()
    {
        if (IsEnabled()) WriteEvent(EvtAppStarting);
    }

    [Event(EvtLaunchContextDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "ancestry={0} | elevated={1} | foreground_image={2} | foreground_class={3} | foreground_is_ancestor={4} | foreground_lock_timeout_ms={5}")]
    public void LaunchContextDetail(
        string ancestry, bool elevated,
        string foreground_image, string foreground_class,
        bool foreground_is_ancestor, int foreground_lock_timeout_ms)
    {
        if (IsEnabled()) WriteEvent(EvtLaunchContextDetail,
            ancestry, elevated, foreground_image, foreground_class,
            foreground_is_ancestor, foreground_lock_timeout_ms);
    }

    [Event(EvtRunIdentity,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle {0} {1} {2} | session={3} | pid={4} | os={5} | supervised={6} | follows_crash={7} | switches={8}")]
    public void RunIdentity(
        string version,
        string stage,
        string build,
        string session,
        int pid,
        string os,
        bool supervised,
        bool follows_crash,
        string switches)
    {
        if (IsEnabled())
            WriteEvent(EvtRunIdentity, version, stage, build, session, pid, os, supervised, follows_crash, switches);
    }

    [Event(EvtLoggingPolicy,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Logging policy")]
    public void LoggingPolicy(
        string ambient,
        string transcription,
        string autocorrect,
        string input,
        string windowing,
        bool app_log_to_disk)
    {
        if (IsEnabled())
            WriteEvent(EvtLoggingPolicy, ambient, transcription, autocorrect, input, windowing, app_log_to_disk);
    }

    [Event(EvtAppReady,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle ready")]
    public void AppReady()
    {
        if (IsEnabled()) WriteEvent(EvtAppReady);
    }

    [Event(EvtShutdownCompleted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Shutdown completed")]
    public void ShutdownCompleted(string work_id, int steps, int failed, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtShutdownCompleted, work_id, steps, failed, elapsed_ms);
    }

}
