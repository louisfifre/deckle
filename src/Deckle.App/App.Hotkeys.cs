using Deckle.App;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Transcription;
using Deckle.Localization;

namespace Deckle.App;

public partial class App
{
    private static void EmitSpeechNotSetUp() =>
        DeckleAppSource.Log.UserFeedbackEmitted(
            0,
            Deckle.Localization.Loc.Get("Feedback_SpeechNotSetUp_Title"),
            Deckle.Localization.Loc.Format(
                "Feedback_SpeechNotSetUp_Body_Format",
                Deckle.Localization.Loc.GetFrom("Deckle.Transcription.Views", "SettingsModuleNavLabel")),
            1);

    private void OnHotkey(int hotkeyId)
    {
        _hotkeyPressTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        _hotkeyPressWaitMs = Math.Max(0, unchecked(Environment.TickCount - NativeMethods.GetMessageTime()));
        AllHotkeyActions().FirstOrDefault(action => action.Id == hotkeyId)?.Invoke();
    }

    private long _hotkeyPressTimestamp;
    private int _hotkeyPressWaitMs;

    private void ToggleRecordingFromHotkey() => ToggleRecordingFromHotkey(rewriteProfileId: null);

    private void ToggleRecordingFromHotkey(string? rewriteProfileId)
    {
        if (_engine is null)
        {
            DeckleAppSource.Log.HotkeyPressIgnored("engine_not_composed");
            EmitSpeechNotSetUp();
            return;
        }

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
                    DeckleAppSource.Log.HotkeyStartDetail(HotkeyChordLabel(RecordHotkeyId));
                }
                _hudWindow?.ShowPreparing(_hotkeyPressTimestamp);
                break;

            case ToggleResult.Stopped:
                DeckleAppSource.Log.HotkeyStop();
                _hudWindow?.SwitchToTranscribing(_hotkeyPressTimestamp);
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
