using Deckle.Catalog;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Diagnostics.Telemetry;
using Deckle.Hud;
using Deckle.Lighting.Ambient;
using Deckle.Modules;
using Deckle.Setup;
using Deckle.Shell;
using Deckle.Shell.TrayMenu;
using Deckle.Transcription;
using Deckle.Localization;

namespace Deckle.App;

public partial class App
{
    private TopmostGuard? _hudTopmostGuard;

    private void InitializeStartupShell(StartupContext context)
    {
        _messageHost = new MessageOnlyHost();

        _cursorSignal = new CursorMovementSignal(_messageHost.Hwnd);

        _hudWindow = new HudWindow(_cursorSignal);

        _overlayManager = new HudOverlayManager(_hudWindow, _hudWindow.DispatcherQueue, _cursorSignal);

        InitializeTranscriptPanel();

        _hudTopmostGuard = new TopmostGuard(KeepHudSurfacesOnTop);

        AppDiagnosticsBootstrap.AttachHudFeedbackSink(
            new AppHudFeedbackSink(
                onReplacement: (sev, title, body) => _hudWindow.ShowUserFeedback(sev, title, body),
                onOverlay:     (sev, title, body) => _overlayManager.Enqueue(sev, title, body)));

        context.Milestone("hudwindow");

        _tray = new TrayIconManager();
        _tray.TaskbarCreated += ReapplyTaskbarTrayAfterExplorerRestart;
        context.Milestone("tray");

        // A Windows session end can kill the process right after WM_ENDSESSION returns, so the log is drained there
        _sessionEndWatcher = new SessionEndWatcher(() => AppDiagnosticsBootstrap.Flush(ExitFlushDeadline));

        if (_engine is not null)
        {
            _engine.FileTranscriptionStarted += () => _hudWindow.ShowFilePreparing();
            _engine.StatusChanged += status =>
            {
                bool isRecording = _engine.IsRecording;
                DeckleAppSource.Log.StatusChanged(status, isRecording);
                _tray.UpdateStatus(
                    _quitPending ? QuitPendingStatus(status) : status, isRecording);
                _lastRecordingState = isRecording;
                ApplyRecordingStateToWindows(isRecording);

                if (isRecording)
                    _hudWindow.ShowRecording();
            };
            _engine.StatusPhaseChanged += phase =>
            {
                _tray.SetRewritingIndicator(phase == StatusPhase.Rewriting);
                if (_engine.IsRecording) return;
                switch (phase)
                {
                    case StatusPhase.Transcribing:
                        _hudWindow.SwitchToTranscribing();
                        break;
                    case StatusPhase.Rewriting:
                        _hudWindow.SwitchToRewriting();
                        break;
                }
            };
            _engine.TranscriptionFinished += outcome =>
            {
                switch (HudCompletion.For(outcome))
                {
                    case HudCompletionMessage.Copied:
                        _hudWindow.ShowCopied();
                        break;
                    case HudCompletionMessage.FileSaved:
                        _hudWindow.ShowFileSaved();
                        break;
                    default:
                        _hudWindow.Hide();
                        break;
                }
            };
            _engine.AudioLevel += _hudWindow.OnAudioLevel;
            _engine.UtteranceProgressChanged += progress =>
                _hudWindow.OnUtteranceProgress(
                    progress.IsActive, progress.Fraction, progress.CompletedUtterances);
        }

        string initialStatus = _engine is not null || !context.TranscriptionPresent
            ? Deckle.Localization.Loc.Get("Status_Ready")
            : Deckle.Localization.Loc.Get("Feedback_SpeechNotSetUp_Title");
        _tray.UpdateStatus(initialStatus, isRecording: false);

        if (context.AmbientPresent)
        {
            if (AmbientSettingsService.Instance.Current.Enabled)
            {
                AmbientSettingsService.Instance.Current.Enabled = false;
                AmbientSettingsService.Instance.Save();
                DeckleAppSource.Log.AmbientMasterForcedOff("boot_policy");
            }

            AmbientSettingsService.Instance.Changed += OnAmbientSettingsChanged;
        }

        _trayDeveloperMenu = new TrayMenuHost(_messageHost.Hwnd, "tray-popup")
        {
            GetIconRect = () => _tray.GetIconRect(),
            Entries = ComposeDeveloperTray(),
        };
        _tray.RightClickRequested += ShowRightClickTray;

        IReadOnlyList<TrayToggle> trayToggles = BuildTrayToggles(context);
        IReadOnlyList<TrayToggle> trayFooterToggles = BuildTrayFooterToggles(context);
        var actions = new List<TrayMenuEntry>();
        actions.AddRange(trayToggles);
        actions.AddRange(trayFooterToggles);
        if (actions.Count > 0) actions.Add(new TrayMenuSeparator());
        actions.Add(new TrayMenuCommand(
            "paste-to-folder",
            () => Loc.Get("TrayMenu_PasteToFolder"),
            () => ShowPasteWindowLazy()));
        if (context.TranscriptionPresent)
        {
            actions.Add(new TrayMenuCommand(
                "record",
                () => Loc.Get(_engine?.IsRecording == true ? "TrayPanel_StopRecording" : "TrayPanel_Record"),
                () => OnHotkey(RecordHotkeyId)));
            actions.Add(new TrayMenuCommand(
                "transcribe-rewrite",
                () => Loc.Get("TrayMenu_TranscribeRewrite"),
                () => ShowTranscribeRewriteWindowLazy()));
        }
        actions.Add(new TrayMenuSeparator());
        actions.Add(new TrayMenuCommand("settings", () => Loc.Get("TrayMenu_Settings"), () => ShowSettingsWindowLazy()));
        actions.Add(new TrayMenuCommand("quit", () => Loc.Get("TrayMenu_Quit"), () => QuitApp()));
        _trayActions = new TrayMenuHost(_messageHost.Hwnd, "tray-actions")
        {
            GetIconRect = () => _tray.GetIconRect(),
            Entries = actions,
        };
        _tray.LeftClickRequested += ShowTrayActions;

        // The shell sends WM_LBUTTONUP before WM_LBUTTONDBLCLK on a tray double click, then a trailing WM_LBUTTONUP.
        _tray.DoubleClickRequested += () => ShowSettingsWindowLazy();

        InitializeTrayIncidents(actions);

        _tray.Register();

        _hotkeyActions = BuildHotkeyActions(context, [.. trayToggles, .. trayFooterToggles]);
        _profileHotkeysAvailable = context.TranscriptionPresent && context.RewritePresent;
        _profileHotkeyActions = BuildProfileHotkeyActions();
        _hotkeyManager = new HotkeyManager(_messageHost.Hwnd, OnHotkey, BuildHotkeyBindings());
        try
        {
            ReportHotkeyFailures(_hotkeyManager.Register());
            _hotkeysInstalled = true;
        }
        catch (Exception)
        {
            DeckleAppSource.Log.UserFeedbackEmitted(
                2,
                Deckle.Localization.Loc.Get("Feedback_HotkeysUnavailable_Title"),
                Deckle.Localization.Loc.Get("Feedback_HotkeysUnavailable_Body"),
                1);
        }
        Settings.SettingsService.Instance.Changed += OnShellSettingsChangedForHotkeys;
        if (_profileHotkeysAvailable)
            Llm.Rewrite.LlmSettingsService.Instance.Changed += OnShellSettingsChangedForHotkeys;
        context.Milestone("hotkeys");

        RecoverInterruptedDictation();
    }

    private void KeepHudSurfacesOnTop()
    {
        _hudWindow?.KeepOnTop();
        _transcriptPanel?.KeepOnTop();
        _overlayManager?.KeepOnTop();
    }
}

