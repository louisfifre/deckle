using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Movies.App;

[EventSource(Name = "Deckle-MoviesApp")]
public sealed class DeckleMoviesAppSource : DeckleEventSource
{
    public static readonly DeckleMoviesAppSource Log = new();

    private DeckleMoviesAppSource() { }

    // Event ids are public in the ETW manifest: never reuse one after deleting an event.
    public const int EvtAppStarting = 1;
    public const int EvtAppEnded = 2;
    public const int EvtUnhandledException = 3;
    public const int EvtSurvivedException = 4;
    public const int EvtSurvivedExceptionRepeated = 5;
    public const int EvtSurvivedStack = 6;

    [Event(EvtAppStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Movies starting")]
    public void AppStarting(string version, string build, string session, int pid)
    {
        if (IsEnabled()) WriteEvent(EvtAppStarting, version, build, session, pid);
    }

    [Event(EvtAppEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Movies ended")]
    public void AppEnded(string session, int pid)
    {
        if (IsEnabled()) WriteEvent(EvtAppEnded, session, pid);
    }

    [Event(EvtUnhandledException,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Movies stopped on an exception nobody handled\norigin={0} | ex_type={1} | ex_message={2}")]
    public void UnhandledException(string origin, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtUnhandledException, origin, ex_type, ex_message);
    }

    [Event(EvtSurvivedException,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An exception was caught and Deckle Movies keeps running\norigin={0} | ex_type={1} | site={2} | ex_message={3}")]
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
