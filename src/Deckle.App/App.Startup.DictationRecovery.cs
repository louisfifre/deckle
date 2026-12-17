using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Transcription;
using Deckle.Localization;

namespace Deckle.App;

public partial class App
{
    private void RecoverInterruptedDictation()
    {
        TranscriptionEngine? engine = _engine;
        var audio = new TakeAudioRecoveryStore(AppPaths.TakeAudioRecoveryFilePath);
        if (engine is null || !(audio.Exists || audio.AttemptedExists))
        {
            RestoreInterruptedDictation();
            return;
        }

        var recovery = new TakeAudioRecovery(
            audio,
            new DictationRecoveryStore(AppPaths.DictationRecoveryFilePath),
            engine.RecoverTakeFromAudioAsync);

        _ = FinishDictationRecoveryAsync(recovery.TryRecoverAsync());
    }

    private async Task FinishDictationRecoveryAsync(Task<TakeAudioRecoveryResult> pending)
    {
        try
        {
            TakeAudioRecoveryResult result = await pending.ConfigureAwait(false);
            if (result.Failed)
            {
                bool textRestored = RestoreInterruptedDictation(announce: false);
                _hudWindow?.ShowError(
                    Loc.Get("Hud_DictationRecoveryFailed_Title"),
                    Loc.Get(textRestored
                        ? "Hud_DictationRecoveryFailed_TextOnly_Body"
                        : "Hud_DictationRecoveryFailed_Body"));
                return;
            }

            if (!result.Recovered)
            {
                RestoreInterruptedDictation();
                return;
            }

            _hudWindow?.ShowDictationRecovered();
            DeckleAppSource.Log.DictationRecovered();
            DeckleAppSource.Log.DictationRecoveredDetail(result.Chars);
        }
        catch (Exception ex)
        {
            DeckleAppSource.Log.CleanupFailed("dictation_recovery", ExceptionTypeName.Of(ex), ex.Message);
            try
            {
                RestoreInterruptedDictation();
            }
            catch (Exception restoreEx)
            {
                DeckleAppSource.Log.CleanupFailed(
                    "dictation_text_recovery", ExceptionTypeName.Of(restoreEx), restoreEx.Message);
            }
        }
    }

    private bool RestoreInterruptedDictation(bool announce = true)
    {
        var store = new DictationRecoveryStore(AppPaths.DictationRecoveryFilePath);
        DictationRecoveryReadStatus status = store.TryRead(out string text);
        if (status == DictationRecoveryReadStatus.Missing) return false;

        DeckleAppSource.Log.DictationRecoveryFound();

        if (status == DictationRecoveryReadStatus.Unreadable || string.IsNullOrWhiteSpace(text))
        {
            string reason = status == DictationRecoveryReadStatus.Unreadable ? "unreadable" : "empty";
            bool deleted = store.Delete();
            DeckleAppSource.Log.DictationRecoveryUnreadable(reason, deleted);
            return false;
        }

        ClipboardWriteResult write = Win32ClipboardWriter.Instance.TryWriteText(text);
        if (!write.Landed)
        {
            DeckleAppSource.Log.DictationRecoveryClipboardFailed(ClipboardFailureReason(write.Status), text.Length);
            return false;
        }

        if (announce) _hudWindow?.ShowDictationRecovered();
        DeckleAppSource.Log.DictationRecovered();
        DeckleAppSource.Log.DictationRecoveredDetail(text.Length);
        if (!store.Delete())
            DeckleAppSource.Log.DictationRecoveryKept("delete_failed");
        return true;
    }

    internal static string ClipboardFailureReason(ClipboardWriteStatus status) => status switch
    {
        ClipboardWriteStatus.AllocFailed          => "alloc_failed",
        ClipboardWriteStatus.OpenFailed           => "clipboard_busy",
        ClipboardWriteStatus.SetDataFailed        => "set_data_refused",
        ClipboardWriteStatus.VerifyMissing        => "verify_missing",
        ClipboardWriteStatus.VerifyLengthMismatch => "verify_length_mismatch",
        _                                         => "unknown",
    };
}
