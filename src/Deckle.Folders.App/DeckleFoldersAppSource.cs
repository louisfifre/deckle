using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Folders.App;

[EventSource(Name = "Deckle-FoldersApp")]
public sealed class DeckleFoldersAppSource : DeckleEventSource
{
    public static readonly DeckleFoldersAppSource Log = new();

    private DeckleFoldersAppSource() { }

    // Event ids are public in the ETW manifest; never reuse an id after deleting an event
    public const int EvtAppStarting = 1;
    public const int EvtAppEnded = 2;
    public const int EvtUnhandledException = 3;
    public const int EvtSurvivedException = 4;
    public const int EvtSurvivedExceptionRepeated = 5;
    public const int EvtSurvivedStack = 6;

    public const int EvtDataRootMoved = 7;
    public const int EvtDataRootNotMoved = 8;
    public const int EvtDataRootMoveFailed = 9;
    public const int EvtModuleFolderKept = 10;
    public const int EvtModuleFolderRenameFailed = 11;

    [Event(EvtDataRootMoved,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Folders moved its data to its new folder")]
    public void DataRootMoved(string from_folder, string to_folder)
    {
        if (IsEnabled()) WriteEvent(EvtDataRootMoved, from_folder, to_folder);
    }

    [Event(EvtDataRootNotMoved,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Folders found its data in two folders and moved nothing; keep the one you want as new_folder and remove the other\nold_folder={0} | new_folder={1}")]
    public void DataRootNotMoved(string old_folder, string new_folder)
    {
        if (IsEnabled()) WriteEvent(EvtDataRootNotMoved, old_folder, new_folder);
    }

    [Event(EvtDataRootMoveFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Folders could not move its data to its new folder and starts empty; close any program using old_folder and start it again\nold_folder={0} | new_folder={1} | ex_type={2} | ex_message={3}")]
    public void DataRootMoveFailed(string old_folder, string new_folder, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtDataRootMoveFailed, old_folder, new_folder, ex_type, ex_message);
    }

    [Event(EvtModuleFolderKept,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Folders moved its data but left the old module folder beside the new one; merge modules\\atelier into modules\\folders by hand\nold_folder={0} | new_folder={1}")]
    public void ModuleFolderKept(string old_folder, string new_folder)
    {
        if (IsEnabled()) WriteEvent(EvtModuleFolderKept, old_folder, new_folder);
    }

    [Event(EvtModuleFolderRenameFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Folders moved its data folder but could not rename the module folder, so the module starts empty; close any program using it, then rename modules\\atelier to modules\\folders by hand\nold_folder={0} | new_folder={1} | ex_type={2} | ex_message={3}")]
    public void ModuleFolderRenameFailed(string old_folder, string new_folder, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtModuleFolderRenameFailed, old_folder, new_folder, ex_type, ex_message);
    }

    [Event(EvtAppStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Folders starting")]
    public void AppStarting(string version, string build, string session, int pid)
    {
        if (IsEnabled()) WriteEvent(EvtAppStarting, version, build, session, pid);
    }

    [Event(EvtAppEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Folders ended")]
    public void AppEnded(string session, int pid)
    {
        if (IsEnabled()) WriteEvent(EvtAppEnded, session, pid);
    }

    [Event(EvtUnhandledException,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Deckle Folders stopped on an exception nobody handled\norigin={0} | ex_type={1} | ex_message={2}")]
    public void UnhandledException(string origin, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtUnhandledException, origin, ex_type, ex_message);
    }

    [Event(EvtSurvivedException,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An exception was caught and Deckle Folders keeps running\norigin={0} | ex_type={1} | site={2} | ex_message={3}")]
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
