using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Orchestration;

[EventSource(Name = "Deckle-Orchestration")]
public sealed class DeckleOrchestrationSource : DeckleEventSource
{
    public static readonly DeckleOrchestrationSource Log = new();

    private DeckleOrchestrationSource() { }

    public const int EvtSettingsLoadWarning = 1;
    public const int EvtSettingsLoadError = 2;
    public const int EvtEntryAdded = 3;
    public const int EvtEntryAddedDetail = 4;
    public const int EvtEntryRemoved = 5;
    public const int EvtEntryRemovedDetail = 6;
    public const int EvtSteamNotFound = 9;
    public const int EvtScanCompleted = 10;
    public const int EvtScanCompletedDetail = 11;
    public const int EvtScanFolderMissing = 12;
    public const int EvtProcessTraceStarted = 14;
    public const int EvtExitWatchUnavailableDetail = 19;
    public const int EvtRuntimeStopped = 22;
    public const int EvtSessionStarted = 23;
    public const int EvtSessionStartedDetail = 24;
    public const int EvtSessionEndedDetail = 26;
    public const int EvtReconcileDetail = 27;
    public const int EvtProfileApplied = 28;
    public const int EvtProfileAppliedDetail = 29;
    public const int EvtProfileRestored = 30;
    public const int EvtDisplayQueryFailed = 36;
    public const int EvtHdrRuleSkipped = 40;
    public const int EvtForegroundPathUnavailable = 41;
    public const int EvtPageActionFailed = 43;
    public const int EvtScanPathSkipped = 44;
    public const int EvtProcessTraceUnavailable = 45;
    public const int EvtProcessTraceUnavailableDetail = 46;
    public const int EvtProcessTraceStopFailed = 47;
    public const int EvtExitWatchUnavailable = 48;
    public const int EvtProcessTraceEventDropped = 49;
    public const int EvtProcessTraceEventDroppedDetail = 50;
    public const int EvtRuntimeStarted = 51;
    public const int EvtSessionEnded = 52;
    public const int EvtProfileRestoredDetail = 53;
    public const int EvtRuleApplyFailed = 54;
    public const int EvtRuleRestoreFailed = 55;
    public const int EvtHdrStateChanged = 56;
    public const int EvtHdrSetFailed = 57;
    public const int EvtForegroundDeliveryFailed = 58;
    public const int EvtProcessTraceStopped = 59;
    public const int EvtProcessTraceLost = 60;
    public const int EvtDetectionStatusChanged = 61;
    public const int EvtReconcileFailed = 62;
    public const int EvtReconcileFailedDetail = 63;
    public const int EvtReconcileRecovered = 64;
    public const int EvtExitWatchCallbackFailed = 65;
    public const int EvtSessionHandlerFailed = 66;
    public const int EvtDisplayQueryFailedDetail = 67;
    public const int EvtDisplayQueryRecovered = 68;
    public const int EvtScanStarted = 69;
    public const int EvtScanFailed = 70;
    public const int EvtSteamLibraryScanned = 71;
    public const int EvtSteamPathUnreadable = 72;
    public const int EvtProcessQuerySkipped = 73;
    public const int EvtForegroundDeliveryFailedDetail = 74;
    public const int EvtForegroundDeliveryRecovered = 75;
    public const int EvtExitWatchCallbackFailedDetail = 76;
    public const int EvtExitWatchCallbackRecovered = 77;
    public const int EvtIconReadFailed = 78;

    [Event(EvtSettingsLoadWarning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The apps and games settings store worked around a problem\nmessage={0}")]
    public void SettingsLoadWarning(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadWarning, message);
    }

    [Event(EvtSettingsLoadError,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The apps and games settings could not be saved or applied\nmessage={0}")]
    public void SettingsLoadError(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadError, message);
    }

    [Event(EvtEntryAdded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An app was added to the registry")]
    public void EntryAdded()
    {
        if (IsEnabled()) WriteEvent(EvtEntryAdded);
    }

    [Event(EvtEntryAddedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "entry_id={0} | display_name={1} | source={2} | process_name={3}")]
    public void EntryAddedDetail(string entry_id, string display_name, string source, string process_name)
    {
        if (IsEnabled()) WriteEvent(EvtEntryAddedDetail, entry_id, display_name, source, process_name);
    }

    [Event(EvtEntryRemoved,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An app was removed from the registry")]
    public void EntryRemoved()
    {
        if (IsEnabled()) WriteEvent(EvtEntryRemoved);
    }

    [Event(EvtEntryRemovedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "entry_id={0}")]
    public void EntryRemovedDetail(string entry_id)
    {
        if (IsEnabled()) WriteEvent(EvtEntryRemovedDetail, entry_id);
    }

    [Event(EvtPageActionFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An action on the apps and games page failed and did nothing\naction={0} | ex_type={1} | ex_message={2}")]
    public void PageActionFailed(string action, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtPageActionFailed, action, ex_type, ex_message);
    }

    [Event(EvtSteamNotFound,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Steam is not installed, so its games are not scanned")]
    public void SteamNotFound()
    {
        if (IsEnabled()) WriteEvent(EvtSteamNotFound);
    }

    [Event(EvtSteamPathUnreadable,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "source={0} | ex_type={1} | ex_message={2}")]
    public void SteamPathUnreadable(string source, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSteamPathUnreadable, source, ex_type, ex_message);
    }

    [Event(EvtScanStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Scanning Steam and the chosen folders")]
    public void ScanStarted(int scan_folders)
    {
        if (IsEnabled()) WriteEvent(EvtScanStarted, scan_folders);
    }

    [Event(EvtScanCompleted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The scan finished")]
    public void ScanCompleted()
    {
        if (IsEnabled()) WriteEvent(EvtScanCompleted);
    }

    [Event(EvtScanCompletedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "steam_found={0} | folder_found={1} | added={2}")]
    public void ScanCompletedDetail(int steam_found, int folder_found, int added)
    {
        if (IsEnabled()) WriteEvent(EvtScanCompletedDetail, steam_found, folder_found, added);
    }

    [Event(EvtScanFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "ex_type={0} | ex_message={1}")]
    public void ScanFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtScanFailed, ex_type, ex_message);
    }

    [Event(EvtSteamLibraryScanned,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "library={0} | manifests={1} | skipped={2}")]
    public void SteamLibraryScanned(string library, int manifests, int skipped)
    {
        if (IsEnabled()) WriteEvent(EvtSteamLibraryScanned, library, manifests, skipped);
    }

    [Event(EvtScanFolderMissing,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "folder={0}")]
    public void ScanFolderMissing(string folder)
    {
        if (IsEnabled()) WriteEvent(EvtScanFolderMissing, folder);
    }

    [Event(EvtScanPathSkipped,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "path={0} | ex_type={1} | ex_message={2}")]
    public void ScanPathSkipped(string path, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtScanPathSkipped, path, ex_type, ex_message);
    }

    [Event(EvtProcessTraceStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Process start events are on")]
    public void ProcessTraceStarted()
    {
        if (IsEnabled()) WriteEvent(EvtProcessTraceStarted);
    }

    [Event(EvtProcessTraceStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Process start events are off")]
    public void ProcessTraceStopped()
    {
        if (IsEnabled()) WriteEvent(EvtProcessTraceStopped);
    }

    [Event(EvtProcessTraceLost,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Process start events stopped — apps are noticed only when they come to the foreground\nstatus={0}")]
    public void ProcessTraceLost(string status)
    {
        if (IsEnabled()) WriteEvent(EvtProcessTraceLost, status);
    }

    [Event(EvtProcessTraceUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Process start events are unavailable until Deckle restarts — apps are noticed only when they come to the foreground\nelevated={0} | ex_type={1} | ex_message={2} | hr={3}")]
    public void ProcessTraceUnavailable(bool elevated, string ex_type, string ex_message, int hr)
    {
        if (IsEnabled()) WriteEvent(EvtProcessTraceUnavailable, elevated, ex_type, ex_message, hr);
    }

    [Event(EvtProcessTraceUnavailableDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "ex_type={0} | ex_message={1} | hr={2}")]
    public void ProcessTraceUnavailableDetail(string ex_type, string ex_message, int hr)
    {
        if (IsEnabled()) WriteEvent(EvtProcessTraceUnavailableDetail, ex_type, ex_message, hr);
    }

    [Event(EvtProcessTraceStopFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "ex_type={0} | ex_message={1}")]
    public void ProcessTraceStopFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtProcessTraceStopFailed, ex_type, ex_message);
    }

    [Event(EvtExitWatchUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "An app cannot be watched for exit — its rules will stay applied until Deckle restarts\npid={0} | win32_error={1}")]
    public void ExitWatchUnavailable(int pid, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtExitWatchUnavailable, pid, win32_error);
    }

    [Event(EvtExitWatchUnavailableDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "pid={0} | win32_error={1}")]
    public void ExitWatchUnavailableDetail(int pid, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtExitWatchUnavailableDetail, pid, win32_error);
    }

    [Event(EvtExitWatchCallbackFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "A process exit could not be handled — its app's rules may stay applied\npid={0} | ex_type={1} | ex_message={2}")]
    public void ExitWatchCallbackFailed(int pid, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtExitWatchCallbackFailed, pid, ex_type, ex_message);
    }

    [Event(EvtExitWatchCallbackFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "pid={0} | ex_type={1} | ex_message={2}")]
    public void ExitWatchCallbackFailedDetail(int pid, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtExitWatchCallbackFailedDetail, pid, ex_type, ex_message);
    }

    [Event(EvtExitWatchCallbackRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "Process exits are handled again")]
    public void ExitWatchCallbackRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtExitWatchCallbackRecovered);
    }

    [Event(EvtProcessTraceEventDropped,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "A process start event was dropped, so that app is noticed only if it comes to the foreground\nstage={0} | ex_type={1} | ex_message={2}")]
    public void ProcessTraceEventDropped(string stage, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtProcessTraceEventDropped, stage, ex_type, ex_message);
    }

    [Event(EvtProcessTraceEventDroppedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "stage={0} | ex_type={1} | ex_message={2}")]
    public void ProcessTraceEventDroppedDetail(string stage, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtProcessTraceEventDroppedDetail, stage, ex_type, ex_message);
    }

    [Event(EvtProcessQuerySkipped,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "stage={0} | pid={1} | ex_type={2} | ex_message={3}")]
    public void ProcessQuerySkipped(string stage, int pid, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtProcessQuerySkipped, stage, pid, ex_type, ex_message);
    }

    [Event(EvtRuntimeStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Watching for listed apps")]
    public void RuntimeStarted(int enabled_entries, bool elevated, bool foreground_monitor)
    {
        if (IsEnabled()) WriteEvent(EvtRuntimeStarted, enabled_entries, elevated, foreground_monitor);
    }

    [Event(EvtRuntimeStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Stopped watching for listed apps")]
    public void RuntimeStopped()
    {
        if (IsEnabled()) WriteEvent(EvtRuntimeStopped);
    }

    [Event(EvtDetectionStatusChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "process_trace={0} | foreground_monitor={1}")]
    public void DetectionStatusChanged(bool process_trace, bool foreground_monitor)
    {
        if (IsEnabled()) WriteEvent(EvtDetectionStatusChanged, process_trace, foreground_monitor);
    }

    [Event(EvtSessionStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "An app session started")]
    public void SessionStarted(string entry_id, int pid)
    {
        if (IsEnabled()) WriteEvent(EvtSessionStarted, entry_id, pid);
    }

    [Event(EvtSessionStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "entry_id={0} | display_name={1} | process_name={2} | pid={3}")]
    public void SessionStartedDetail(string entry_id, string display_name, string process_name, int pid)
    {
        if (IsEnabled()) WriteEvent(EvtSessionStartedDetail, entry_id, display_name, process_name, pid);
    }

    [Event(EvtSessionEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "An app session ended")]
    public void SessionEnded(string entry_id, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtSessionEnded, entry_id, reason);
    }

    [Event(EvtSessionEndedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "entry_id={0} | display_name={1}")]
    public void SessionEndedDetail(string entry_id, string display_name)
    {
        if (IsEnabled()) WriteEvent(EvtSessionEndedDetail, entry_id, display_name);
    }

    [Event(EvtSessionHandlerFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "An app session event could not be handled\nkind={0} | entry_id={1} | ex_type={2} | ex_message={3}")]
    public void SessionHandlerFailed(string kind, string entry_id, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSessionHandlerFailed, kind, entry_id, ex_type, ex_message);
    }

    [Event(EvtReconcileDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "enabled_entries={0} | process_trace={1} | processes_seen={2}")]
    public void ReconcileDetail(int enabled_entries, bool process_trace, int processes_seen)
    {
        if (IsEnabled()) WriteEvent(EvtReconcileDetail, enabled_entries, process_trace, processes_seen);
    }

    [Event(EvtReconcileFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Detection could not catch up with the app list\nex_type={0} | ex_message={1} | site={2}")]
    public void ReconcileFailed(string ex_type, string ex_message, string site)
    {
        if (IsEnabled()) WriteEvent(EvtReconcileFailed, ex_type, ex_message, site);
    }

    [Event(EvtReconcileFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "ex_type={0} | ex_message={1} | site={2}")]
    public void ReconcileFailedDetail(string ex_type, string ex_message, string site)
    {
        if (IsEnabled()) WriteEvent(EvtReconcileFailedDetail, ex_type, ex_message, site);
    }

    [Event(EvtReconcileRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "Detection caught up with the app list again")]
    public void ReconcileRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtReconcileRecovered);
    }

    [Event(EvtProfileApplied,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "App rules applied")]
    public void ProfileApplied(string entry_id, int changes)
    {
        if (IsEnabled()) WriteEvent(EvtProfileApplied, entry_id, changes);
    }

    [Event(EvtProfileAppliedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "entry_id={0} | effects={1} | changes={2}")]
    public void ProfileAppliedDetail(string entry_id, string effects, int changes)
    {
        if (IsEnabled()) WriteEvent(EvtProfileAppliedDetail, entry_id, effects, changes);
    }

    [Event(EvtProfileRestored,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "App rules restored")]
    public void ProfileRestored(string entry_id, int restored)
    {
        if (IsEnabled()) WriteEvent(EvtProfileRestored, entry_id, restored);
    }

    [Event(EvtProfileRestoredDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "entry_id={0} | restored={1} | total={2}")]
    public void ProfileRestoredDetail(string entry_id, int restored, int total)
    {
        if (IsEnabled()) WriteEvent(EvtProfileRestoredDetail, entry_id, restored, total);
    }

    [Event(EvtRuleApplyFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "App rules could not be applied — the app runs without them\nentry_id={0} | effect={1} | ex_type={2} | ex_message={3}")]
    public void RuleApplyFailed(string entry_id, string effect, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtRuleApplyFailed, entry_id, effect, ex_type, ex_message);
    }

    [Event(EvtRuleRestoreFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A rule could not be undone, so what it changed stays changed\nentry_id={0} | effect={1} | ex_type={2} | ex_message={3}")]
    public void RuleRestoreFailed(string entry_id, string effect, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtRuleRestoreFailed, entry_id, effect, ex_type, ex_message);
    }

    [Event(EvtDisplayQueryFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "The monitor list could not be read — HDR rules are skipped\nwin32_error={0}")]
    public void DisplayQueryFailed(int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtDisplayQueryFailed, win32_error);
    }

    [Event(EvtDisplayQueryFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Windowing,
           Message = "win32_error={0}")]
    public void DisplayQueryFailedDetail(int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtDisplayQueryFailedDetail, win32_error);
    }

    [Event(EvtDisplayQueryRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Windowing,
           Tags = ObservationTags.Milestone,
           Message = "The monitor list can be read again")]
    public void DisplayQueryRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtDisplayQueryRecovered);
    }

    [Event(EvtHdrStateChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "device={0} | old_state={1} | new_state={2} | api={3}")]
    public void HdrStateChanged(string device, bool old_state, bool new_state, string api)
    {
        if (IsEnabled()) WriteEvent(EvtHdrStateChanged, device, old_state, new_state, api);
    }

    [Event(EvtHdrSetFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "HDR could not be switched on a monitor, so it stays as it was\ndevice={0} | win32_error={1} | api={2}")]
    public void HdrSetFailed(string device, int win32_error, string api)
    {
        if (IsEnabled()) WriteEvent(EvtHdrSetFailed, device, win32_error, api);
    }

    [Event(EvtHdrRuleSkipped,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "device={0} | reason={1}")]
    public void HdrRuleSkipped(string device, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtHdrRuleSkipped, device, reason);
    }

    [Event(EvtForegroundPathUnavailable,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "pid={0} | process_name={1}")]
    public void ForegroundPathUnavailable(int pid, string process_name)
    {
        if (IsEnabled()) WriteEvent(EvtForegroundPathUnavailable, pid, process_name);
    }

    [Event(EvtForegroundDeliveryFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "A foreground change could not be delivered\npid={0} | ex_type={1} | ex_message={2}")]
    public void ForegroundDeliveryFailed(int pid, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtForegroundDeliveryFailed, pid, ex_type, ex_message);
    }

    [Event(EvtForegroundDeliveryFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "pid={0} | ex_type={1} | ex_message={2}")]
    public void ForegroundDeliveryFailedDetail(int pid, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtForegroundDeliveryFailedDetail, pid, ex_type, ex_message);
    }

    [Event(EvtIconReadFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An app icon could not be read, so the app shows without one\nfile_name={0} | ex_type={1} | hresult={2}")]
    public void IconReadFailed(string file_name, string ex_type, int hresult)
    {
        if (IsEnabled()) WriteEvent(EvtIconReadFailed, file_name, ex_type, hresult);
    }

    [Event(EvtForegroundDeliveryRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "Foreground changes are delivered again")]
    public void ForegroundDeliveryRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtForegroundDeliveryRecovered);
    }
}
