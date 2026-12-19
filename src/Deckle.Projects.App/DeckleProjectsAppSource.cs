using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Projects.App;

[EventSource(Name = "Deckle-ProjectsApp")]
public sealed class DeckleProjectsAppSource : DeckleEventSource
{
    public static readonly DeckleProjectsAppSource Log = new();

    private DeckleProjectsAppSource() { }

    // Event ids are public in the ETW manifest: never reuse one after deleting an event.
    public const int EvtAppStarting = 1;
    public const int EvtAppEnded = 2;
    public const int EvtUnhandledException = 3;
    public const int EvtSurvivedException = 4;
    public const int EvtSurvivedExceptionRepeated = 5;
    public const int EvtSurvivedStack = 6;

    public const int EvtDataCopied = 7;
    public const int EvtDataCopyFailed = 8;
    public const int EvtRunsOutliveApp = 9;

    [Event(EvtDataCopied,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Projects copied the projects the published Deckle kept")]
    public void DataCopied(string from_folder, string to_folder, int files)
    {
        if (IsEnabled()) WriteEvent(EvtDataCopied, from_folder, to_folder, files);
    }

    [Event(EvtDataCopyFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Projects could not copy the projects the published Deckle kept and starts empty; close it and start it again\nold_folder={0} | new_folder={1} | ex_type={2} | ex_message={3}")]
    public void DataCopyFailed(string old_folder, string new_folder, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtDataCopyFailed, old_folder, new_folder, ex_type, ex_message);
    }

    [Event(EvtRunsOutliveApp,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Deckle Projects closed while actions run in their terminals; they go on unfollowed")]
    public void RunsOutliveApp(int runs)
    {
        if (IsEnabled()) WriteEvent(EvtRunsOutliveApp, runs);
    }

    [Event(EvtAppStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Projects starting")]
    public void AppStarting(string version, string build, string session, int pid)
    {
        if (IsEnabled()) WriteEvent(EvtAppStarting, version, build, session, pid);
    }

    [Event(EvtAppEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Projects ended")]
    public void AppEnded(string session, int pid)
    {
        if (IsEnabled()) WriteEvent(EvtAppEnded, session, pid);
    }

    [Event(EvtUnhandledException,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Projects stopped on an exception nobody handled\norigin={0} | ex_type={1} | ex_message={2}")]
    public void UnhandledException(string origin, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtUnhandledException, origin, ex_type, ex_message);
    }

    [Event(EvtSurvivedException,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An exception was caught and Deckle Projects keeps running\norigin={0} | ex_type={1} | site={2} | ex_message={3}")]
    public void SurvivedException(string origin, string ex_type, string site, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSurvivedException, origin, ex_type, site, ex_message);
    }

    [Event(EvtSurvivedExceptionRepeated,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "origin={0} | ex_type={1} | site={2} | occurrences={3}")]
    public void SurvivedExceptionRepeated(string origin, string ex_type, string site, int occurrences)
    {
        if (IsEnabled()) WriteEvent(EvtSurvivedExceptionRepeated, origin, ex_type, site, occurrences);
    }

    [Event(EvtSurvivedStack,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "stack_trace={0}")]
    public void SurvivedStack(string stack_trace)
    {
        if (IsEnabled()) WriteEvent(EvtSurvivedStack, stack_trace);
    }
}
