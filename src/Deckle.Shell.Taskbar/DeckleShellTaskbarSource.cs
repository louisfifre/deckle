using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Shell.Taskbar;

[EventSource(Name = "Deckle-Taskbar")]
public sealed class DeckleShellTaskbarSource : DeckleEventSource
{
    public static readonly DeckleShellTaskbarSource Log = new();

    private DeckleShellTaskbarSource() { }

    public const int EvtTrayPromotionStarted         = 1;
    public const int EvtTrayPromotionStartedDetail   = 2;
    public const int EvtTrayPromotionStopped         = 3;
    public const int EvtTrayPromotionStoppedDetail   = 4;
    public const int EvtTrayIconsPromotedDetail      = 5;
    public const int EvtTrayPassFailed               = 6;
    public const int EvtTrayPassRecovered            = 7;
    public const int EvtTrayWatcherStateChanged      = 8;
    public const int EvtTrayWatcherFailed            = 9;
    public const int EvtTraySnapshotUnreadable       = 10;
    public const int EvtSettingsLoadWarning          = 15;
    public const int EvtSettingsLoadError            = 16;
    public const int EvtExplorerRestartReapplyFailed = 17;
    public const int EvtNativeEngineInjected         = 18;
    public const int EvtNativeEngineConnected        = 19;
    public const int EvtNativeEngineDisconnected     = 20;
    public const int EvtNativeEngineUnavailable      = 21;
    public const int EvtNativeEngineNote             = 22;
    public const int EvtNativeEngineWarning          = 24;
    public const int EvtNativeEngineError            = 25;
    public const int EvtTaskbarPartsChanged          = 26;
    public const int EvtTaskbarPartSkipped           = 27;
    public const int EvtTaskbarPartNotInEffect       = 28;
    public const int EvtTaskbarPartProblemEnded      = 29;
    public const int EvtTaskbarEngineStopUnconfirmed = 30;
    public const int EvtTaskbarCustomizerFailed      = 31;
    public const int EvtWindowsKeyFocusArmed         = 32;
    public const int EvtWindowsKeyFocusDisarmed      = 33;
    public const int EvtWindowsKeyFocusUnavailable   = 34;
    public const int EvtWindowsKeyTapHandledDetail   = 35;
    public const int EvtWindowsKeyInjectionFailed    = 36;
    public const int EvtWindowsKeyInjectionRecovered = 37;
    public const int EvtSymbolsDownloaded            = 38;
    public const int EvtSymbolLookupFailed           = 39;
    public const int EvtNativeEngineBuildMismatch    = 40;
    public const int EvtNativeEngineHeldOff          = 41;
    public const int EvtTaskbarPipeServerFailed      = 42;
    public const int EvtTaskbarPipeServerRecovered   = 43;
    public const int EvtTaskbarPipeLineFailed        = 44;
    public const int EvtTaskbarEngineUnsupported     = 45;

    [Event(EvtTrayPromotionStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Showing every tray icon on the taskbar")]
    public void TrayPromotionStarted()
    {
        if (IsEnabled()) WriteEvent(EvtTrayPromotionStarted);
    }

    [Event(EvtTrayPromotionStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "trigger={0} | icons={1} | promoted={2} | snapshot={3}")]
    public void TrayPromotionStartedDetail(string trigger, int icons, int promoted, string snapshot)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtTrayPromotionStartedDetail, trigger, icons, promoted, snapshot);
    }

    [Event(EvtTrayPromotionStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Gave the tray icons back to Windows")]
    public void TrayPromotionStopped()
    {
        if (IsEnabled()) WriteEvent(EvtTrayPromotionStopped);
    }

    [Event(EvtTrayPromotionStoppedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "written={0} | icons={1}")]
    public void TrayPromotionStoppedDetail(int written, int icons)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtTrayPromotionStoppedDetail, written, icons);
    }

    [Event(EvtTrayIconsPromotedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "trigger={0} | promoted={1} | icons={2}")]
    public void TrayIconsPromotedDetail(string trigger, int promoted, int icons)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtTrayIconsPromotedDetail, trigger, promoted, icons);
    }

    [Event(EvtTrayPassFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The tray icons could not be brought in line with the setting, so they may not match it\ntrigger={0} | error={1}")]
    public void TrayPassFailed(string trigger, string error)
    {
        if (IsEnabled()) WriteEvent(EvtTrayPassFailed, trigger, error);
    }

    [Event(EvtTrayPassRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The tray icons match the setting again")]
    public void TrayPassRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtTrayPassRecovered);
    }

    [Event(EvtTrayWatcherStateChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "state={0}")]
    public void TrayWatcherStateChanged(string state)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtTrayWatcherStateChanged, state);
    }

    [Event(EvtTrayWatcherFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Stopped watching for new tray icons, so icons that appear later may land in the overflow\nstep={0} | error={1}")]
    public void TrayWatcherFailed(string step, string error)
    {
        if (IsEnabled()) WriteEvent(EvtTrayWatcherFailed, step, error);
    }

    [Event(EvtTraySnapshotUnreadable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The tray icon snapshot could not be read, so what the icons held before cannot be given back\nex_type={0} | backup={1}")]
    public void TraySnapshotUnreadable(string ex_type, string backup)
    {
        if (IsEnabled()) WriteEvent(EvtTraySnapshotUnreadable, ex_type, backup);
    }

    [Event(EvtExplorerRestartReapplyFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The tray icons could not be kept on the taskbar after Explorer restarted\nex_type={0} | ex_message={1}")]
    public void ExplorerRestartReapplyFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtExplorerRestartReapplyFailed, ex_type, ex_message);
    }

    [Event(EvtSettingsLoadWarning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar settings store worked around a problem\nmessage={0}")]
    public void SettingsLoadWarning(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadWarning, message);
    }

    [Event(EvtSettingsLoadError,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar settings could not be saved or applied\nmessage={0}")]
    public void SettingsLoadError(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadError, message);
    }

    [Event(EvtNativeEngineInjected,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Sent the taskbar engine into explorer")]
    public void NativeEngineInjected(string trigger)
    {
        if (IsEnabled()) WriteEvent(EvtNativeEngineInjected, trigger);
    }

    [Event(EvtNativeEngineConnected,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The taskbar engine connected from explorer")]
    public void NativeEngineConnected(int explorer_pid, int protocol)
    {
        if (IsEnabled()) WriteEvent(EvtNativeEngineConnected, explorer_pid, protocol);
    }

    [Event(EvtNativeEngineDisconnected,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The taskbar engine disconnected")]
    public void NativeEngineDisconnected(string outcome)
    {
        if (IsEnabled()) WriteEvent(EvtNativeEngineDisconnected, outcome);
    }

    [Event(EvtNativeEngineUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar engine could not be started\nstep={0} | win32_error={1} | hr={2}")]
    public void NativeEngineUnavailable(string step, int win32_error, int hr)
    {
        if (IsEnabled()) WriteEvent(EvtNativeEngineUnavailable, step, win32_error, hr);
    }

    [Event(EvtNativeEngineNote,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar engine reported progress")]
    public void NativeEngineNote(string name, string fields)
    {
        if (IsEnabled()) WriteEvent(EvtNativeEngineNote, name, fields);
    }

    [Event(EvtNativeEngineWarning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar engine worked around a problem\nname={0} | engine_message={1} | fields={2}")]
    public void NativeEngineWarning(string name, string engine_message, string fields)
    {
        if (IsEnabled()) WriteEvent(EvtNativeEngineWarning, name, engine_message, fields);
    }

    [Event(EvtNativeEngineError,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar engine failed\nname={0} | engine_message={1} | fields={2}")]
    public void NativeEngineError(string name, string engine_message, string fields)
    {
        if (IsEnabled()) WriteEvent(EvtNativeEngineError, name, engine_message, fields);
    }

    [Event(EvtTaskbarPartsChanged,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The taskbar customization changed")]
    public void TaskbarPartsChanged(string parts)
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarPartsChanged, parts);
    }

    [Event(EvtTaskbarEngineUnsupported,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The taskbar engine is not started: this machine is not supported")]
    public void TaskbarEngineUnsupported(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarEngineUnsupported, reason);
    }

    [Event(EvtTaskbarPartSkipped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A taskbar customization is on but was left out")]
    public void TaskbarPartSkipped(string part, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarPartSkipped, part, reason);
    }

    [Event(EvtTaskbarPartNotInEffect,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A taskbar customization is not in effect, so the taskbar may not look as asked\npart={0} | problem={1}")]
    public void TaskbarPartNotInEffect(string part, string problem)
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarPartNotInEffect, part, problem);
    }

    [Event(EvtTaskbarPartProblemEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A taskbar customization problem ended")]
    public void TaskbarPartProblemEnded(string part)
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarPartProblemEnded, part);
    }

    [Event(EvtTaskbarEngineStopUnconfirmed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar engine did not confirm that it stopped\ntarget={0}")]
    public void TaskbarEngineStopUnconfirmed(string target)
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarEngineStopUnconfirmed, target);
    }

    // XAML Diagnostics are never initialized twice in one process, so a newer engine cannot replace the resident one.
    [Event(EvtNativeEngineBuildMismatch,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar engine already in place is another build, and stays until its process restarts\ntarget={0} | resident={1} | offered={2}")]
    public void NativeEngineBuildMismatch(string target, string resident, string offered)
    {
        if (IsEnabled()) WriteEvent(EvtNativeEngineBuildMismatch, target, resident, offered);
    }

    [Event(EvtNativeEngineHeldOff,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar engine is no longer sent into its process, which kept dying just after receiving it; restart Deckle to try again\ntarget={0} | quick_losses={1} | window_s={2}")]
    public void NativeEngineHeldOff(string target, int quick_losses, int window_s)
    {
        if (IsEnabled()) WriteEvent(EvtNativeEngineHeldOff, target, quick_losses, window_s);
    }

    [Event(EvtTaskbarPipeServerFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The channel to the taskbar engine failed, so the engine cannot reach Deckle until it is served again\nex_type={0} | retry_s={1}")]
    public void TaskbarPipeServerFailed(string ex_type, int retry_s)
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarPipeServerFailed, ex_type, retry_s);
    }

    [Event(EvtTaskbarPipeServerRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The channel to the taskbar engine is served again")]
    public void TaskbarPipeServerRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarPipeServerRecovered);
    }

    [Event(EvtTaskbarPipeLineFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A message from the taskbar engine could not be handled and was dropped\nex_type={0}")]
    public void TaskbarPipeLineFailed(string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarPipeLineFailed, ex_type);
    }

    [Event(EvtTaskbarCustomizerFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The taskbar customization could not be applied\ntrigger={0} | ex_type={1}")]
    public void TaskbarCustomizerFailed(string trigger, string ex_type)
    {
        if (IsEnabled()) WriteEvent(EvtTaskbarCustomizerFailed, trigger, ex_type);
    }

    [Event(EvtSymbolsDownloaded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Downloaded Microsoft's public symbols for a taskbar module")]
    public void SymbolsDownloaded(string module, long size_bytes, int duration_s)
    {
        if (IsEnabled()) WriteEvent(EvtSymbolsDownloaded, module, size_bytes, duration_s);
    }

    [Event(EvtSymbolLookupFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Could not read where a function of the taskbar lives, so the bar keeps its thickness\nmodule={0} | reason={1}")]
    public void SymbolLookupFailed(string module, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtSymbolLookupFailed, module, reason);
    }

    [Event(EvtWindowsKeyFocusArmed,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Windows key now brings the taskbar forward instead of opening Start")]
    public void WindowsKeyFocusArmed()
    {
        if (IsEnabled()) WriteEvent(EvtWindowsKeyFocusArmed);
    }

    [Event(EvtWindowsKeyFocusDisarmed,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "The Windows key opens Start again")]
    public void WindowsKeyFocusDisarmed()
    {
        if (IsEnabled()) WriteEvent(EvtWindowsKeyFocusDisarmed);
    }

    [Event(EvtWindowsKeyFocusUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The Windows key could not be set to bring the taskbar forward, so it keeps opening Start\nreason={0}")]
    public void WindowsKeyFocusUnavailable(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtWindowsKeyFocusUnavailable, reason);
    }

    [Event(EvtWindowsKeyTapHandledDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "sent={0}")]
    public void WindowsKeyTapHandledDetail(bool sent)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle)) return;
        WriteEvent(EvtWindowsKeyTapHandledDetail, sent);
    }

    [Event(EvtWindowsKeyInjectionFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Windows refused a key press Deckle sent, so the Windows key may open Start or do nothing\nstep={0} | win32_error={1}")]
    public void WindowsKeyInjectionFailed(string step, int win32_error)
    {
        if (IsEnabled()) WriteEvent(EvtWindowsKeyInjectionFailed, step, win32_error);
    }

    [Event(EvtWindowsKeyInjectionRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "Windows accepted the Windows key presses again")]
    public void WindowsKeyInjectionRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtWindowsKeyInjectionRecovered);
    }
}