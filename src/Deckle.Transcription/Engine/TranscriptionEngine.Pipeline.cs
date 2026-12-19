using System.Runtime.InteropServices;
using Deckle.Audio;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Telemetry;
using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.Transcription;
using Deckle.Localization;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    private async Task<TranscriptionResult?> ConsumeMonolithicAudioAsync(
        ReadOnlyMemory<float> audio,
        CancellationToken cancellationToken,
        TranscriptionContext? context = null)
    {
        TranscriptionResult result;
        try
        {
            result = await _backend.TranscribeAsync(
                audio,
                segment => NewSegment?.Invoke(segment),
                cancellationToken,
                context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (ex is OperationCanceledException)
            {
                DeckleCancellationSource.Log.OperationCancelled(
                    CancelledOperations.WhispTranscribe, CancellationReasons.Upstream, -1);
            }
            else
            {
                DeckleWhispSource.Log.TranscriptionFailed("exception", -1, ExceptionTypeName.Of(ex), ex.Message);
            }
            EmitUserFeedback(FB_ERROR,
                Loc.Get("Engine_TranscriptionFailed_Title"),
                Loc.Get("Engine_TranscriptionFailed_Body"),
                FB_REPLACEMENT);
            RaiseStatus(StatusPhase.Failed, Loc.Get("Status_TranscriptionFailed"));
            FinishTake(
                TranscriptionOutcome.None,
                ex is OperationCanceledException
                    ? TakeEndReasons.Cancelled
                    : TakeEndReasons.TranscriptionFailed);
            return null;
        }

        if (result.ResultCode != 0 && !result.Aborted)
        {
            DeckleWhispSource.Log.TranscriptionFailed(
                result.ErrorReason ?? "native_error", result.ResultCode, "", "");
            EmitUserFeedback(FB_ERROR,
                Loc.Get("Engine_TranscriptionFailed_Title"),
                Loc.Get("Engine_TranscriptionFailed_Body"),
                FB_REPLACEMENT);
            RaiseStatus(StatusPhase.Failed, Loc.Get("Status_TranscriptionFailed"));
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.TranscriptionFailed);
            return null;
        }

        return result;
    }
}
