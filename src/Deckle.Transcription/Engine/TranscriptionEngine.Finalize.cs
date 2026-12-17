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
    private static (string Title, string Body) LocalizeMicError(MicErrorKind kind, uint err) => kind switch
    {
        MicErrorKind.NotDetected => (Loc.Get("MicError_NotDetected_Title"), Loc.Get("MicError_NotDetected_Body")),
        MicErrorKind.InUse       => (Loc.Get("MicError_InUse_Title"),       Loc.Get("MicError_InUse_Body")),
        _                        => (Loc.Get("MicError_Unavailable_Title"),
                                     Loc.Format("MicError_Unavailable_Body_Format", MicrophoneCapture.FormatErrorCode(err))),
    };


    private TranscriptionOutcome FinalizeTranscription(
        PipelineProduction production,
        TranscriptionDelivery delivery,
        bool announceCompletion = true)
    {
        string rawText = production.RawText;
        bool isFileRun = delivery.IsFile;
        double recordingDurationSec = _recordingSw?.Elapsed.TotalSeconds ?? 0;

        if (isFileRun)
        {
            FinalizeRewrite fileRewrite = ApplyRewrite(rawText, rawText, isFileRun: true);
            FinalizeDelivery fileDelivery = DeliverTranscript(fileRewrite.Text, delivery);
            RecordPipelineMetrics(
                production,
                rawText,
                fileRewrite,
                fileDelivery,
                clipboardMs: 0,
                isFileRun: true,
                recordingDurationSec);
            if (announceCompletion)
                FinishTake(
                    fileDelivery.Outcome,
                    fileDelivery.Outcome == TranscriptionOutcome.None ? TakeEndReasons.WriteFailed : null);
            return fileDelivery.Outcome;
        }

        string firstCopy = production.StreamingRewrite?.Rewriter is { Profile: not null } streamed
            ? streamed.Snapshot()
            : rawText;
        var clipboardStopwatch = System.Diagnostics.Stopwatch.StartNew();
        bool rawCopySucceeded = CopyToClipboard(firstCopy);
        clipboardStopwatch.Stop();
        long stopToTextMs = MsSinceStop();
        if (!rawCopySucceeded)
        {
            DeckleWhispSource.Log.DictationNotDelivered("raw_copy_failed", _recovery?.Exists ?? false);
            if (announceCompletion)
                RaiseStatus(StatusPhase.Ready, Loc.Get("Status_Ready"));
            if (announceCompletion)
                FinishTake(TranscriptionOutcome.None, TakeEndReasons.CopyFailed);
            return TranscriptionOutcome.None;
        }

        ClearRecovery();

        var rewriteWatch = System.Diagnostics.Stopwatch.StartNew();
        FinalizeRewrite rewrite = ApplyRewrite(rawText, firstCopy, isFileRun, production.StreamingRewrite);
        rewriteWatch.Stop();
        long stopToDeliveredMs = MsSinceStop();
        RewriteStepPlan plan = production.StreamingRewrite?.Plan
            ?? RewriteProfileSelection.ForTake(_host.Llm, TakeProfileId, streamingTranscription: false);
        if (rewrite.Text != rawText)
            RaiseTranscriptChanged(rewrite.Text, TranscriptChangeKind.Revised);
        FinalizeDelivery delivered = DeliverTranscript(rewrite.Text, delivery);

        RecordPipelineMetrics(
            production,
            rawText,
            rewrite,
            delivered,
            clipboardStopwatch.ElapsedMilliseconds,
            isFileRun,
            recordingDurationSec,
            new StopWaitTimings(stopToTextMs, rewriteWatch.ElapsedMilliseconds, stopToDeliveredMs, plan.StartChars));
        if (announceCompletion)
            FinishTake(delivered.Outcome);
        return delivered.Outcome;
    }

    private long MsSinceStop()
    {
        long stamp = _stopTimestamp;
        return stamp == 0
            ? 0
            : (long)Math.Round(System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds);
    }

    private FinalizeDelivery DeliverTranscript(string text, TranscriptionDelivery delivery)
    {
        TranscriptionOutcome outcome = delivery.IsFile
            ? WriteFileTranscript(text, delivery.SourceAudioPath!)
            : TranscriptionOutcome.ClipboardOnly;
        return new FinalizeDelivery(outcome);
    }

    private readonly record struct FinalizeDelivery(TranscriptionOutcome Outcome);

    private TranscriptionOutcome WriteFileTranscript(string fullText, string audioPath)
    {
        try
        {
            string written = TranscriptFileWriter.Write(fullText, audioPath);
            DeckleWhispSource.Log.FileTranscriptionSaved();
            DeckleWhispSource.Log.FileTranscriptionSavedDetail(written, fullText.Length);
            return TranscriptionOutcome.SavedToFile;
        }
        catch (Exception ex) when (
            ex is IOException or UnauthorizedAccessException
               or ArgumentException or NotSupportedException)
        {
            DeckleWhispSource.Log.FileTranscriptionWriteFailed(ExceptionTypeName.Of(ex), ex.Message);
            EmitUserFeedback(FB_WARN,
                Loc.Get("FileTranscription_WriteFailed_Title"),
                Loc.Get("FileTranscription_WriteFailed_Body"),
                FB_OVERLAY);
            return TranscriptionOutcome.None;
        }
    }

    private bool CopyToClipboard(string text)
    {
        ClipboardWriteResult r = _clipboard.TryWriteText(text);

        if (r.Status == ClipboardWriteStatus.AllocFailed)
        {
            DeckleWhispSource.Log.ClipboardAllocFailed();
            DeckleWhispSource.Log.ClipboardAllocFailedDetail(r.ByteCount, r.Handle);
            EmitUserFeedback(FB_ERROR,
                Loc.Get("Engine_ClipboardCopyFailed_Memory_Title"),
                Loc.Get("Engine_ClipboardCopyFailed_Memory_Body"),
                FB_REPLACEMENT);
            return false;
        }

        if (r.Status == ClipboardWriteStatus.OpenFailed)
        {
            DeckleWhispSource.Log.ClipboardOpenFailed(r.ByteCount);
            EmitUserFeedback(FB_ERROR,
                Loc.Get("Engine_ClipboardUnavailable_Title"),
                Loc.Get("Engine_ClipboardUnavailable_Body"),
                FB_REPLACEMENT);
            return false;
        }

        if (r.Status == ClipboardWriteStatus.SetDataFailed)
        {
            DeckleWhispSource.Log.ClipboardSetDataFailed(r.ByteCount);
            EmitUserFeedback(FB_ERROR,
                Loc.Get("Engine_ClipboardCopyFailed_Refused_Title"),
                Loc.Get("Engine_ClipboardCopyFailed_Refused_Body"),
                FB_REPLACEMENT);
            return false;
        }

        if (r.Status == ClipboardWriteStatus.VerifyMissing)
        {
            DeckleWhispSource.Log.ClipboardVerifyMissing();
            EmitUserFeedback(FB_WARN,
                Loc.Get("Engine_ClipboardIncomplete_Unverified_Title"),
                Loc.Get("Engine_ClipboardIncomplete_Unverified_Body"),
                FB_OVERLAY);
        }
        else if (r.Status == ClipboardWriteStatus.VerifyLengthMismatch)
        {
            DeckleWhispSource.Log.ClipboardVerifyMismatch();
            DeckleWhispSource.Log.ClipboardVerifyMismatchDetail(r.ExpectedChars, r.ActualChars);
            EmitUserFeedback(FB_WARN,
                Loc.Get("Engine_ClipboardIncomplete_LengthMismatch_Title"),
                Loc.Get("Engine_ClipboardIncomplete_LengthMismatch_Body"),
                FB_OVERLAY);
        }

        DeckleWhispSource.Log.ClipboardCopied();
        DeckleWhispSource.Log.ClipboardCopyComplete(r.ExpectedChars, r.ByteCount, r.Handle);
        return true;
    }
}
