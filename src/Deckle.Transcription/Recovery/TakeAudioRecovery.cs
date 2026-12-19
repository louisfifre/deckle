using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public readonly record struct TakeAudioRecoveryResult(bool Recovered, int Chars = 0, bool Failed = false)
{
    internal static TakeAudioRecoveryResult Failure { get; } = new(false, 0, true);
}

public sealed class TakeAudioRecovery(
    TakeAudioRecoveryStore audio,
    DictationRecoveryStore text,
    Func<float[], Task<RecoveredTake>> transcribe)
{
    internal static readonly TimeSpan AttemptedMarkerLifetime = TimeSpan.FromHours(24);

    public bool HasWork => audio.Exists || audio.AttemptedExists;

    public async Task<TakeAudioRecoveryResult> TryRecoverAsync()
    {
        if (audio.AttemptedExists)
        {
            if (audio.AttemptedAge is { } age && age >= AttemptedMarkerLifetime)
            {
                bool dropped = audio.DeleteAttempted();
                DeckleWhispSource.Log.TakeAudioAttemptExpired(age.TotalSeconds, dropped);
            }

            if (audio.AttemptedExists)
            {
                DeckleWhispSource.Log.TakeAudioRecoverySkipped("previous_attempt_crashed", kept: true);
                return TakeAudioRecoveryResult.Failure;
            }
        }

        if (!audio.Exists) return default;

        if (!audio.MarkAttempted())
        {
            DeckleWhispSource.Log.TakeAudioRecoverySkipped("attempt_marker_failed", kept: audio.Exists);
            return TakeAudioRecoveryResult.Failure;
        }

        TakeAudioRead read = audio.TryReadAttempted();
        if (read.Status != TakeAudioReadStatus.Restored)
        {
            bool kept = audio.RestoreAttempted();
            DeckleWhispSource.Log.TakeAudioRecoverySkipped("unreadable", kept);
            return TakeAudioRecoveryResult.Failure;
        }

        if (read.Samples.Length == 0)
        {
            bool deleted = audio.DeleteAttempted();
            DeckleWhispSource.Log.TakeAudioRecoverySkipped("empty", kept: !deleted);
            return default;
        }

        string workId = WorkId.Next();
        var stopwatch = Stopwatch.StartNew();
        DeckleWhispSource.Log.TakeAudioRecoveryStarted(workId, read.Seconds, read.Records, read.TailLost);

        RecoveredTake result;
        try
        {
            result = await transcribe(read.Samples).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            bool kept = audio.RestoreAttempted();
            DeckleWhispSource.Log.TakeAudioRecoveryFailed(
                workId, "exception", ExceptionTypeName.Of(ex), kept, stopwatch.ElapsedMilliseconds);
            return TakeAudioRecoveryResult.Failure;
        }

        switch (result.Status)
        {
            case RecoveredTakeStatus.Delivered:
                audio.DeleteAttempted();
                text.Delete();
                DeckleWhispSource.Log.TakeAudioRecovered(
                    workId, result.Chars, read.Seconds, stopwatch.ElapsedMilliseconds);
                return new TakeAudioRecoveryResult(true, result.Chars);

            case RecoveredTakeStatus.NoText:
                bool discarded = audio.DeleteAttempted();
                DeckleWhispSource.Log.TakeAudioRecoveryFailed(
                    workId, "no_text", "", kept: !discarded, stopwatch.ElapsedMilliseconds);
                return default;

            default:
                bool restored = audio.RestoreAttempted();
                DeckleWhispSource.Log.TakeAudioRecoveryFailed(
                    workId,
                    result.Status == RecoveredTakeStatus.NotStarted ? "engine_busy" : "transcription_failed",
                    "",
                    restored,
                    stopwatch.ElapsedMilliseconds);
                return TakeAudioRecoveryResult.Failure;
        }
    }
}
