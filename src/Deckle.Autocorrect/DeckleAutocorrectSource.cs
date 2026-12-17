using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Autocorrect;

[EventSource(Name = "Deckle-Autocorrect")]
public sealed class DeckleAutocorrectSource : DeckleEventSource
{
    public static readonly DeckleAutocorrectSource Log = new();

    private DeckleAutocorrectSource() { }

    internal static bool IsActivityDetailEnabled(EventLevel level, EventKeywords keywords)
        => OperationalLogAdmission.IsDetailEnabled(
            OperationalLogActivity.Autocorrect, Log, level, keywords);

    internal static bool IsActivitySummaryEnabled(EventLevel level, EventKeywords keywords)
        => OperationalLogAdmission.IsSummaryEnabled(
            OperationalLogActivity.Autocorrect, Log, level, keywords);

    public const int EvtEngineStarted      = 1;
    public const int EvtEngineStopped      = 2;
    public const int EvtSurfaceChanged     = 3;
    public const int EvtCorrectionApplied  = 4;
    public const int EvtCorrectionDetail   = 5;
    public const int EvtLearningSignal     = 8;
    public const int EvtActivityRollup     = 9;
    public const int EvtEnrollmentSuggested = 10;
    public const int EvtLexiconLoadComplete = 11;
    public const int EvtEngineReady         = 12;
    public const int EvtInjectionRecovered  = 24;
    public const int EvtInjectionEpisodeDetail = 25;
    public const int EvtPersonalDictionarySanitized = 28;
    public const int EvtExternalMutationBurst = 29;
    public const int EvtDomainPackMerged      = 30;
    public const int EvtEngineStartFailed     = 42;
    public const int EvtInjectionFailing      = 43;
    public const int EvtSystemLanguagesFallback = 47;
    public const int EvtLearningStoreUnreadable = 48;
    public const int EvtLearningStoreLoaded   = 49;
    public const int EvtDomainPackManifestUnreadable = 52;
    public const int EvtSettingsLoadWarning = 53;
    public const int EvtSettingsLoadError = 54;

    [Event(EvtEngineStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Autocorrect armed")]
    public void EngineStarted()
    {
        if (IsEnabled()) WriteEvent(EvtEngineStarted);
    }

    [Event(EvtEngineStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Autocorrect stopped")]
    public void EngineStopped(string outcome)
    {
        if (IsEnabled()) WriteEvent(EvtEngineStopped, outcome);
    }

    [Event(EvtEngineStartFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Autocorrect could not start, so typing is not corrected\nreason={0}")]
    public void EngineStartFailed(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtEngineStartFailed, reason);
    }

    public static class EngineStartFailureReasons
    {
        public const string HostStartFailed = "host_start_failed";
    }

    [Event(EvtLexiconLoadComplete,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "load_ms={0} | entries={1}")]
    public void LexiconLoadComplete(long load_ms, long entries)
    {
        if (IsEnabled()) WriteEvent(EvtLexiconLoadComplete, load_ms, entries);
    }

    [Event(EvtDomainPackMerged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "pack={0} | forms={1}")]
    public void DomainPackMerged(string pack, int forms)
    {
        if (IsEnabled()) WriteEvent(EvtDomainPackMerged, pack, forms);
    }

    [Event(EvtEngineReady,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Autocorrect ready")]
    public void EngineReady()
    {
        if (IsEnabled()) WriteEvent(EvtEngineReady);
    }

    [Event(EvtPersonalDictionarySanitized,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "removed={0}")]
    public void PersonalDictionarySanitized(int removed)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtPersonalDictionarySanitized, removed);
    }

    [Event(EvtSystemLanguagesFallback,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The system language list is unavailable, so the UI language is used\nfallback={0} | ex_type={1} | ex_message={2}")]
    public void SystemLanguagesFallback(string fallback, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSystemLanguagesFallback, fallback, ex_type, ex_message);
    }

    [Event(EvtLearningStoreUnreadable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A learning store is unreadable, so its feature stays inert\nstore={0} | reason={1} | ex_type={2} | ex_message={3}")]
    public void LearningStoreUnreadable(string store, string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtLearningStoreUnreadable, store, reason, ex_type, ex_message);
    }

    [Event(EvtLearningStoreLoaded,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "store={0} | records_read={1} | records_skipped={2}")]
    public void LearningStoreLoaded(string store, int records_read, int records_skipped)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtLearningStoreLoaded, store, records_read, records_skipped);
    }

    [Event(EvtDomainPackManifestUnreadable,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "pack={0} | ex_type={1} | ex_message={2}")]
    public void DomainPackManifestUnreadable(string pack, string ex_type, string ex_message)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtDomainPackManifestUnreadable, pack, ex_type, ex_message);
    }

    public static class LearningStoreReasons
    {
        public const string MalformedJson = "malformed_json";
        public const string NotAnArray    = "not_an_array";
        public const string ReadFailed    = "read_failed";
    }

    [Event(EvtSurfaceChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "process={0} | editable={1} | password={2} | enrolled={3} | probe={4}")]
    public void SurfaceChanged(string process, bool editable, bool password, bool enrolled, string probe)
    {
        if (!IsActivityDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Capture)) return;
        WriteEvent(EvtSurfaceChanged, process, editable, password, enrolled, probe);
    }

    [Event(EvtCorrectionApplied,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A word was corrected")]
    public void CorrectionApplied()
    {
        if (!IsActivityDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtCorrectionApplied);
    }

    [Event(EvtCorrectionDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "reason={0} | original_len={1} | replacement_len={2} | backspaces={3}")]
    public void CorrectionDetail(string reason, int original_len, int replacement_len, int backspaces)
    {
        if (!IsActivityDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtCorrectionDetail, reason, original_len, replacement_len, backspaces);
    }

    [Event(EvtInjectionFailing,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "Text injection is failing, corrections may not reach this app\nwin32_error={0}")]
    public void InjectionFailing(int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtInjectionFailing, win32_error);
    }

    [Event(EvtInjectionRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "Text injection recovered")]
    public void InjectionRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtInjectionRecovered);
    }

    [Event(EvtInjectionEpisodeDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "outcome={0} | failures={1} | backspaces={2} | text_len={3}")]
    public void InjectionEpisodeDetail(
        string outcome, int failures, int backspaces, int text_len)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtInjectionEpisodeDetail, outcome, failures, backspaces, text_len);
    }

    [Event(EvtExternalMutationBurst,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "outcome={0} | backspaces={1} | text_units={2}")]
    public void ExternalMutationBurst(string outcome, int backspaces, int text_units)
    {
        if (!IsActivityDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtExternalMutationBurst, outcome, backspaces, text_units);
    }

    public static class ExternalMutationOutcomes
    {
        public const string Reconciled = "reconciled";
        public const string Unmodeled = "unmodeled";
        public const string Unsupported = "unsupported";
        public const string ProtectedSurface = "protected_surface";
    }

    [Event(EvtLearningSignal,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "signal={0}")]
    public void LearningSignal(string signal)
    {
        if (!IsActivityDetailEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtLearningSignal, signal);
    }

    [Event(EvtActivityRollup,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Tags = ObservationTags.Summary,
           Message = "commits={0} | corrections={1} | re_edited={2} | learning_signals={3} | gated_surfaces={4}")]
    public void ActivityRollup(int commits, int corrections, int re_edited, int learning_signals, int gated_surfaces)
    {
        if (!IsActivitySummaryEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Heartbeat)) return;
        WriteEvent(EvtActivityRollup, commits, corrections, re_edited, learning_signals, gated_surfaces);
    }

    [Event(EvtEnrollmentSuggested,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "enrollment suggested")]
    public void EnrollmentSuggested(string process)
    {
        if (IsEnabled()) WriteEvent(EvtEnrollmentSuggested, process);
    }

    [Event(EvtSettingsLoadWarning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The autocorrect settings store worked around a problem\nmessage={0}")]
    public void SettingsLoadWarning(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadWarning, message);
    }

    [Event(EvtSettingsLoadError,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The autocorrect settings could not be saved or applied\nmessage={0}")]
    public void SettingsLoadError(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadError, message);
    }
}
