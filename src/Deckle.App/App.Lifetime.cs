using Deckle.App;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Hosting;
using Deckle.Transcription;
using Deckle.Localization;

namespace Deckle.App;

public partial class App
{
    private const string SecondInstanceFileName = "second-instance.txt";
    private ResidentInstance? _residentInstance;

    private static bool _residentMutexAbandoned;

    private string? _residentRefusal;

    private bool TryAcquireResidentOwnership()
    {
        ResidentInstance? instance = ResidentInstance.TryAcquire(AppIdentity.Current, out string? failure);
        if (instance is null)
        {
            _residentRefusal = failure is null
                ? "another Deckle is resident"
                : $"the resident gate could not be created ({failure})";
            return false;
        }

        _residentInstance = instance;
        _residentMutexAbandoned = instance.Abandoned;
        return true;
    }

    private void NoteSecondInstanceRejected() =>
        NoteFile.Append(
            Path.Combine(AppPaths.DiagnosticsDirectory, SecondInstanceFileName),
            $"pid={Environment.ProcessId} | {_residentRefusal ?? "another Deckle is resident"}, this one exits",
            DateTimeOffset.Now);

    private void ReleaseResidentOwnership()
    {
        ResidentInstance? instance = _residentInstance;
        _residentInstance = null;
        if (instance is null) return;

        if (instance.Release() is { } ex)
            DeckleAppSource.Log.ResidentMutexReleaseFailed(ex.GetType().Name, ex.Message);
    }

    private static readonly TimeSpan QuitWorkBound = TimeSpan.FromSeconds(60);

    private int _quitStarted;

    private volatile bool _quitPending;

    private string QuitPendingStatus(string status) =>
        Deckle.Localization.Loc.Format("Status_QuitPending_Format", status);

    private void QuitApp(Action? restart = null)
    {
        if (Interlocked.Exchange(ref _quitStarted, 1) != 0)
        {
            DeckleAppSource.Log.ShutdownRequestIgnored();
            return;
        }

        string workId = WorkId.Next();
        DeckleAppSource.Log.ShutdownRequested(workId);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        TranscriptionEngine? engine = _engine;
        if (engine is null || !engine.IsBusy)
        {
            ExitApp(workId, stopwatch, restart);
            return;
        }

        bool wasRecording = engine.IsRecording;
        _quitPending = true;
        try
        {
            _tray?.UpdateStatus(
                QuitPendingStatus(Deckle.Localization.Loc.Get(
                    wasRecording ? "Status_Recording" : "Status_Transcribing")),
                isRecording: false);
            if (wasRecording) _hudWindow?.SwitchToTranscribing();
        }
        catch (Exception ex)
        {
            DeckleAppSource.Log.ShutdownStepFailed("quit_pending_status", ex.GetType().Name, ex.Message);
        }

        var ui = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _ = Task.Run(() =>
        {
            QuitSequence.Run(
                () => engine.FinishInFlightWork(workId, QuitWorkBound),
                ex => DeckleAppSource.Log.ShutdownStepFailed("work_drain", ex.GetType().Name, ex.Message),
                () =>
                {
                    if (ui is null || !ui.TryEnqueue(() => ExitApp(workId, stopwatch, restart)))
                        ExitApp(workId, stopwatch, restart);
                });
        });
    }

    private void ExitApp(string workId, System.Diagnostics.Stopwatch stopwatch, Action? restart)
    {
        int steps = 0;
        int failed = 0;
        void TryShutdown(string step, Action action)
        {
            steps++;
            try { action(); }
            catch (Exception ex)
            {
                failed++;
                DeckleAppSource.Log.ShutdownStepFailed(step, ex.GetType().Name, ex.Message);
            }
        }

        TryShutdown("settings_flush", () => Settings.SettingsService.Instance.Flush());
        TryShutdown("update_checks_stop", StopUpdateChecks);
        TryShutdown("hotkeys_dispose", () => _hotkeyManager?.Dispose());
        TryShutdown("tray_dispose", () => _tray?.Dispose());
        TryShutdown("tray_menu_dispose", () => _trayDeveloperMenu?.Dispose());
        TryShutdown("tray_actions_dispose", () => _trayActions?.Dispose());
        TryShutdown("cursor_signal_dispose", () => _cursorSignal?.Dispose());
        TryShutdown("message_host_dispose", () => _messageHost?.Dispose());
        TryShutdown("hud_topmost_guard_dispose", () => _hudTopmostGuard?.Dispose());
        TryShutdown("overlay_manager_dispose", () => _overlayManager?.Dispose());
        TryShutdown("engine_dispose", () => _engine?.Dispose());
        TryShutdown("trackpad_shutdown", ShutdownTrackpad);
        TryShutdown("taskbar_cover_shutdown", ShutdownTaskbarCover);
        TryShutdown("taskbar_shutdown", ShutdownTaskbar);
        TryShutdown("foreground_watcher_dispose", () => _foregroundWatcher?.Dispose());
        TryShutdown("precision_scroll_shutdown", ShutdownPrecisionScroll);
        TryShutdown("orchestration_shutdown", ShutdownOrchestration);
        TryShutdown("taskbar_windows_key_shutdown", ShutdownTaskbarWindowsKey);
        TryShutdown("paragraph_rewrite_shutdown", ShutdownParagraphRewrite);
        TryShutdown("autocorrect_shutdown", ShutdownAutocorrect);
        TryShutdown("anytype_mcp_shutdown", ShutdownAnytypeMcp);
        TryShutdown("ambient_engine_dispose", () =>
        {
            if (_ambientEngine is not null
                && !_ambientEngine.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("Ambient engine teardown exceeded five seconds.");
            }
        });

        MarkRunEnded();
        ReleaseResidentOwnership();
        if (restart is not null)
        {
            steps++;
            try { restart(); }
            catch (Exception ex)
            {
                failed++;
                DeckleAppSource.Log.RelaunchFailed(ex.GetType().Name, ex.Message);
            }
        }

        DeckleAppSource.Log.ShutdownCompleted(workId, steps, failed, stopwatch.ElapsedMilliseconds);
        Environment.Exit(0);
    }

    public static void RestartApp(string? pageTag = null)
    {
        DeckleAppSource.Log.RestartRequested();
        FlushSettingsBeforeRestart();

        if (Current is App app)
        {
            app.QuitApp(() =>
            {
                string? exePath = Environment.ProcessPath;
                if (exePath is null)
                {
                    DeckleAppSource.Log.RestartSpawnSkipped("process_path_unknown");
                    return;
                }
                string args = pageTag is not null
                    ? $"--settings \"{pageTag}\""
                    : "--settings";
                DeckleAppSource.Log.RestartSpawnNewProcess(exePath, args);
                var child = System.Diagnostics.Process.Start(exePath, args);
                DeckleAppSource.Log.RestartSpawned(child?.Id ?? 0);
            });
        }
    }

    public static void RestartViaShellExecute(string args = "")
    {
        DeckleAppSource.Log.PostBuildRestartRequested();
        FlushSettingsBeforeRestart();

        if (Current is App app)
        {
            app.QuitApp(() =>
            {
                string? exePath = Environment.ProcessPath;
                if (exePath is null)
                {
                    DeckleAppSource.Log.RestartSpawnSkipped("process_path_unknown");
                    return;
                }
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = args,
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? "",
                };
                DeckleAppSource.Log.PostBuildShellExecute(exePath);
                var child = System.Diagnostics.Process.Start(psi);
                DeckleAppSource.Log.RestartSpawned(child?.Id ?? 0);
            });
        }
    }

    private void RestartAppFromTray()
    {
        DeckleAppSource.Log.RestartFromTrayRequested();
        FlushSettingsBeforeRestart();
        QuitApp(() =>
        {
            string? exePath = Environment.ProcessPath;
            if (exePath is null)
            {
                DeckleAppSource.Log.RestartSpawnSkipped("process_path_unknown");
                return;
            }
            DeckleAppSource.Log.RestartSpawnNewProcess(exePath, "");
            var child = System.Diagnostics.Process.Start(exePath);
            DeckleAppSource.Log.RestartSpawned(child?.Id ?? 0);
        });
    }

    private static void FlushSettingsBeforeRestart()
    {
        try { Settings.SettingsService.Instance.Flush(); }
        catch (Exception ex)
        {
            DeckleAppSource.Log.RestartSettingsFlushFailed(ex.GetType().Name, ex.Message);
        }
    }
}
