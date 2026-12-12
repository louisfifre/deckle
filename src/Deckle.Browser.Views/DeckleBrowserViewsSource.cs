using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Browser.Views;

// Browser window provider: the web view's start and its failure. No event
// carries an address, a page title or a domain: what a person visits never
// reaches the log (deckle-logging), so a line names a stage and a duration
// only.
[EventSource(Name = "Deckle-BrowserViews")]
public sealed class DeckleBrowserViewsSource : DeckleEventSource
{
    public static readonly DeckleBrowserViewsSource Log = new();

    private DeckleBrowserViewsSource() { }

    // IDs are public in the ETW manifest; never reuse an id after deleting an
    // event.
    public const int EvtWebViewReady = 1;
    public const int EvtWebViewFailed = 2;
    public const int EvtSessionSaveFailed = 3;
    public const int EvtPageSuspended = 4;
    public const int EvtEngineVersion = 5;
    public const int EvtTrackingPreventionFailed = 6;
    public const int EvtProcessFailed = 7;
    public const int EvtAdblockEngineBuilt = 8;
    public const int EvtAdblockListFailed = 9;
    public const int EvtAdblockBuildFailed = 10;
    public const int EvtUboResourcesConverted = 11;
    public const int EvtUboResourcesFailed = 12;
    public const int EvtGestureStarted = 13;
    public const int EvtGestureEnded = 14;
    public const int EvtNavigationStarted = 15;
    public const int EvtNavigationEnded = 16;
    public const int EvtActivitySummary = 17;
    // 18 retired (CosmeticScriptLate: the document is no longer held for its cosmetic script).
    public const int EvtUboReleaseChecked = 19;
    public const int EvtFullScreenChanged = 20;
    public const int EvtCosmeticScriptMissed = 21;
    public const int EvtWebAppShellFailed = 22;
    public const int EvtSessionFileSetAside = 23;
    public const int EvtBlockerOffListFailed = 24;
    public const int EvtBookmarksFileFailed = 25;

    // The bookmarks file could not be read at launch: an empty list started
    // (stage "load"), or a change could not be written (stage "save"). The
    // exception's type only: never the path, an address or a name.
    [Event(EvtBookmarksFileFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The bookmarks file failed\nstage={0} | ex_type={1}")]
    public void BookmarksFileFailed(string stage, string ex_type)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtBookmarksFileFailed, stage, ex_type);
    }

    // The list of sites where the ad blocker is off could not be read
    // (stage "load": it was dropped and the blocker is on everywhere) or
    // written (stage "save"). Neither the path nor a site.
    [Event(EvtBlockerOffListFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The list of sites where the ad blocker is off failed\nstage={0} | ex_type={1}")]
    public void BlockerOffListFailed(string stage, string ex_type)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtBlockerOffListFailed, stage, ex_type);
    }

    // The session file could not be read at launch: it was copied aside and an
    // empty session started. Neither the path nor the content.
    [Event(EvtSessionFileSetAside,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A damaged session file was set aside and an empty session started")]
    public void SessionFileSetAside()
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtSessionFileSetAside);
    }

    // What Windows refused of an installed app: its taskbar identity on the
    // window ("window") or its Start menu entry ("shortcut"). Never the site.
    [Event(EvtWebAppShellFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "An app's {0} could not be given to Windows\nex_type={1}")]
    public void WebAppShellFailed(string what, string ex_type)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtWebAppShellFailed, what, ex_type);
    }

    [Event(EvtSessionSaveFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The Browser session could not be saved\nex_type={0}")]
    public void SessionSaveFailed(string ex_type)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtSessionSaveFailed, ex_type);
    }

    // A hidden page was asked to suspend; the outcome only, never which page.
    [Event(EvtPageSuspended,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "suspended={0}")]
    public void PageSuspended(bool suspended)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtPageSuspended, suspended);
    }

    [Event(EvtWebViewReady,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "duration_ms={0}")]
    public void WebViewReady(long duration_ms)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtWebViewReady, duration_ms);
    }

    [Event(EvtWebViewFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The Browser window could not start its web view\nex_type={0} | ex_message={1}")]
    public void WebViewFailed(string ex_type, string ex_message)
    {
        if (IsEnabled(EventLevel.Error, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtWebViewFailed, ex_type, ex_message);
    }

    // The web engine's own version: a machine fact, not something visited.
    [Event(EvtEngineVersion,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "engine_version={0}")]
    public void EngineVersion(string engine_version)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtEngineVersion, engine_version);
    }

    [Event(EvtTrackingPreventionFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Strict tracking prevention could not be applied\nex_type={0}")]
    public void TrackingPreventionFailed(string ex_type)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtTrackingPreventionFailed, ex_type);
    }

    // A web view process ended badly: which kind of process, never which page.
    [Event(EvtProcessFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A web view process failed\nprocess_kind={0}")]
    public void ProcessFailed(string process_kind)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtProcessFailed, process_kind);
    }

    // The ad blocker's engine was built from the lists kept on disk: two numbers.
    [Event(EvtAdblockEngineBuilt,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "rule_count={0} | duration_ms={1}")]
    public void AdblockEngineBuilt(int rule_count, long duration_ms)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtAdblockEngineBuilt, rule_count, duration_ms);
    }

    // A filter list could not be fetched: the list's own name (EasyList...), never a page.
    [Event(EvtAdblockListFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A filter list could not be downloaded\nlist_name={0}")]
    public void AdblockListFailed(string list_name)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtAdblockListFailed, list_name);
    }

    [Event(EvtAdblockBuildFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The ad blocker's engine could not be built\nex_type={0}")]
    public void AdblockBuildFailed(string ex_type)
    {
        if (IsEnabled(EventLevel.Error, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtAdblockBuildFailed, ex_type);
    }

    // uBlock Origin's scriptlets were converted to the engine's resources: two numbers.
    [Event(EvtUboResourcesConverted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "resource_count={0} | duration_ms={1}")]
    public void UboResourcesConverted(int resource_count, long duration_ms)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtUboResourcesConverted, resource_count, duration_ms);
    }

    // The scriptlets could not be fetched or converted: fixed words, never an address.
    [Event(EvtUboResourcesFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "uBlock Origin's scriptlets could not be prepared\nstage={0} | reason={1}")]
    public void UboResourcesFailed(string stage, string reason)
    {
        if (IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtUboResourcesFailed, stage, reason);
    }

    // A gesture of the person (a click, a key, a drag) begins and ends in the
    // window: gesture_kind is a BrowserGesture's name, never a page. The end's
    // duration is the time the window spent on it, so a slow gesture reads
    // in the file alone.
    [Event(EvtGestureStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A gesture started")]
    public void GestureStarted(string gesture_kind, string work_id)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtGestureStarted, gesture_kind, work_id);
    }

    [Event(EvtGestureEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A gesture ended")]
    public void GestureEnded(string gesture_kind, string outcome, long duration_ms, string work_id)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtGestureEnded, gesture_kind, outcome, duration_ms, work_id);
    }

    // A top-level navigation of a page starts and ends: the outcome and the
    // engine's error status name, never the address.
    [Event(EvtNavigationStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A page navigation started")]
    public void NavigationStarted(string work_id)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtNavigationStarted, work_id);
    }

    [Event(EvtNavigationEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A page navigation ended")]
    public void NavigationEnded(string outcome, string web_error, long duration_ms, string work_id)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtNavigationEnded, outcome, web_error, duration_ms, work_id);
    }

    // What the pages did many times a second since the last summary, counted
    // and never logged one by one: the requests they made, how many the blocker
    // stopped, the changes of their label, source and icon, the navigations that
    // began, the lists of suggestions, the finds and the reads of a playing page's
    // media (the comfort's bursts), and the stalls of the window's UI thread (a tick of the 100 ms
    // watch more than 200 ms late) with the worst lateness. Written every 10 s
    // while any of it is not zero, and once more as a window closes.
    [Event(EvtActivitySummary,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Summary,
           Message = "interval_ms={0} | web_requests_count={1} | blocked_requests_count={2} | label_changes_count={3} | source_changes_count={4} | icon_changes_count={5} | navigations_count={6} | suggestion_lists_count={7} | find_searches_count={8} | media_reads_count={9} | ui_stalls_count={10} | worst_stall_ms={11}")]
    public void ActivitySummary(
        long interval_ms, long web_requests_count, long blocked_requests_count, long label_changes_count, long source_changes_count,
        long icon_changes_count, long navigations_count, long suggestion_lists_count, long find_searches_count, long media_reads_count,
        long ui_stalls_count, long worst_stall_ms)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtActivitySummary, interval_ms, web_requests_count, blocked_requests_count, label_changes_count,
                source_changes_count, icon_changes_count, navigations_count, suggestion_lists_count, find_searches_count, media_reads_count,
                ui_stalls_count, worst_stall_ms);
    }

    // uBlock Origin's latest release was looked at: the tag in force (dotted numbers,
    // empty when none) and which of current, refreshed, first or failed it came to.
    [Event(EvtUboReleaseChecked,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "uBlock Origin's scriptlets were checked\ntag={0} | outcome={1}")]
    public void UboReleaseChecked(string tag, string outcome)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtUboReleaseChecked, tag, outcome);
    }

    // The window entered or left full screen, and whether the page asked for
    // it (its Fullscreen API) rather than F11. Never which page.
    [Event(EvtFullScreenChanged,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The Browser window changed its full screen\nfull_screen={0} | by_page={1}")]
    public void FullScreenChanged(bool full_screen, bool by_page)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtFullScreenChanged, full_screen, by_page);
    }

    // The cosmetic script added at a navigation's start missed its document (a page
    // from the cache opens before the add completes), so the shell ran it in the
    // page at its DOMContentLoaded. Never which page.
    [Event(EvtCosmeticScriptMissed,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The cosmetic script missed its document and was run in the page")]
    public void CosmeticScriptMissed()
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtCosmeticScriptMissed);
    }
}
