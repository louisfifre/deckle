using Deckle.App;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Transcription;
using Deckle.Localization;

namespace Deckle.App;

public partial class App
{
    // A take or a file asked for while the engine is not composed. The page
    // is named by its own nav label: the strings once said "Dictation", a
    // page that had been renamed Transcription.
    private static void EmitSpeechNotSetUp() =>
        DeckleAppSource.Log.UserFeedbackEmitted(
            0, // Info
            Deckle.Localization.Loc.Get("Feedback_SpeechNotSetUp_Title"),
            Deckle.Localization.Loc.Format(
                "Feedback_SpeechNotSetUp_Body_Format",
                Deckle.Localization.Loc.GetFrom("Deckle.Transcription.Views", "SettingsModuleNavLabel")),
            1); // Overlay

    // The tray panel's Record button lands here too.
    private void OnHotkey(int hotkeyId)
    {
        // Taken first: the HUD times its first frame from this instant.
        _hotkeyPressTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        // How long the press waited in the window's message queue before
        // reaching here: the microphone opens only after this wait, so a busy
        // interface thread is speech lost at the start of a take. Measured
        // from the message's own posting time; a click on the tray's Record
        // button measures its click message the same way.
        _hotkeyPressWaitMs = Math.Max(0, unchecked(Environment.TickCount - NativeMethods.GetMessageTime()));
        AllHotkeyActions().FirstOrDefault(action => action.Id == hotkeyId)?.Invoke();
    }

    private long _hotkeyPressTimestamp;
    private int _hotkeyPressWaitMs;

    private void ToggleRecordingFromHotkey() => ToggleRecordingFromHotkey(rewriteProfileId: null);

    // rewriteProfileId: the profile whose own shortcut was pressed, null for
    // Record. The engine uses it only when the press starts a take.
    private void ToggleRecordingFromHotkey(string? rewriteProfileId)
    {
        if (_engine is null)
        {
            // No engine means speech is not provisioned.
            DeckleAppSource.Log.HotkeyPressIgnored("engine_not_composed");
            EmitSpeechNotSetUp();
            return;
        }

        // Without a profile, the engine picks one at finalize from the take's
        // length and the active profile (RewriteProfileSelection).
        var result = _engine.RequestToggle(rewriteProfileId);

        switch (result)
        {
            case ToggleResult.Started:
                DeckleAppSource.Log.HotkeyStart(_hotkeyPressWaitMs);
                if (OperationalLogAdmission.IsDetailEnabled(
                        OperationalLogActivity.Transcription,
                        DeckleAppSource.Log,
                        System.Diagnostics.Tracing.EventLevel.Verbose,
                        (System.Diagnostics.Tracing.EventKeywords)Keywords.Capture))
                {
                    // The tray's Record item runs this same path: the label
                    // is the bound chord, not proof it was pressed.
                    DeckleAppSource.Log.HotkeyStartDetail(HotkeyChordLabel(RecordHotkeyId));
                }
                _hudWindow?.ShowPreparing(_hotkeyPressTimestamp);
                break;

            case ToggleResult.Stopped:
                DeckleAppSource.Log.HotkeyStop();
                // Acknowledged here at once: the next engine status only fires
                // after the streaming drain decodes the queued speech, so the chrono
                // would keep ticking and the stop would feel laggy. The later
                // status-driven SwitchToTranscribing is an idempotent no-op.
                _hudWindow?.SwitchToTranscribing(_hotkeyPressTimestamp);
                // The tray and the windows leave Recording at the press too:
                // the microphone closes here, while the next engine status
                // waits for the drain and can come seconds later.
                string transcribing = Deckle.Localization.Loc.Get("Status_Transcribing");
                _tray?.UpdateStatus(
                    _quitPending ? QuitPendingStatus(transcribing) : transcribing,
                    isRecording: false);
                _lastRecordingState = false;
                ApplyRecordingStateToWindows(false);
                break;

            case ToggleResult.IgnoredBusy:
            case ToggleResult.IgnoredDisposed:
                break;
        }
    }
}
