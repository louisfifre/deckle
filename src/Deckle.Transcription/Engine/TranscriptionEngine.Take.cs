using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    private string _takeWorkId = "";
    private System.Diagnostics.Stopwatch? _takeSw;
    private int _takeOpen;

    private void BeginTake(string kind)
    {
        EndTake(TakeOutcomes.Abandoned, TakeEndReasons.WorkerExit);

        _takeWorkId = WorkId.Next();
        _takeSw = System.Diagnostics.Stopwatch.StartNew();
        Volatile.Write(ref _takeOpen, 1);
        DeckleWhispSource.Log.TakeStarted(_takeWorkId, kind, _transcriptionId);
    }

    private void EndTake(string outcome, string reason)
    {
        if (Interlocked.Exchange(ref _takeOpen, 0) == 0) return;
        DeckleWhispSource.Log.TakeEnded(
            _takeWorkId, outcome, reason, _takeSw?.ElapsedMilliseconds ?? 0);

        SettleTakeAudio(outcome, reason);
    }

    private void FinishTake(TranscriptionOutcome outcome, string? reason = null)
    {
        EndTake(TakeOutcomeName(outcome, reason), reason ?? TakeEndReasons.Delivered);
        RaiseFinished(outcome);
    }

    internal static string TakeOutcomeName(TranscriptionOutcome outcome, string? reason) => outcome switch
    {
        TranscriptionOutcome.ClipboardOnly => TakeOutcomes.ClipboardOnly,
        TranscriptionOutcome.SavedToFile   => TakeOutcomes.SavedToFile,
        _ => IsFailureReason(reason) ? TakeOutcomes.Failed : TakeOutcomes.None,
    };

    internal static bool IsFailureReason(string? reason) => reason is
        TakeEndReasons.MicrophoneError
        or TakeEndReasons.ModelNotLoaded
        or TakeEndReasons.ModelNotReady
        or TakeEndReasons.TranscriptionFailed
        or TakeEndReasons.TranscriptionUnavailable
        or TakeEndReasons.Incomplete
        or TakeEndReasons.CopyFailed
        or TakeEndReasons.WriteFailed
        or TakeEndReasons.PipelineCrashed;
}
