using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Localization;

namespace Deckle.Transcription;

public enum RecoveredTakeStatus
{
    Delivered,

    NotStarted,

    NoText,

    Failed,
}

public readonly record struct RecoveredTake(RecoveredTakeStatus Status, int Chars = 0);

public sealed partial class TranscriptionEngine
{
    public Task<RecoveredTake> RecoverTakeFromAudioAsync(float[] audio)
    {
        ArgumentNullException.ThrowIfNull(audio);
        var notStarted = Task.FromResult(new RecoveredTake(RecoveredTakeStatus.NotStarted));
        if (_disposed) return notStarted;

        var done = new TaskCompletionSource<RecoveredTake>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        ToggleResult started;
        lock (_lifecycleLock)
            started = TryStartAudioRecoveryLocked(audio, done);

        return started == ToggleResult.Started ? done.Task : notStarted;
    }

    private ToggleResult TryStartAudioRecoveryLocked(
        float[] audio, TaskCompletionSource<RecoveredTake> done)
    {
        if (_disposed || _finishing) return ToggleResult.IgnoredDisposed;

        if (Interlocked.CompareExchange(
                ref _state,
                (int)PipelineState.Starting,
                (int)PipelineState.Idle)
            != (int)PipelineState.Idle)
        {
            return (PipelineState)Volatile.Read(ref _state) == PipelineState.Disposed
                ? ToggleResult.IgnoredDisposed
                : ToggleResult.IgnoredBusy;
        }

        _idleEvent.Reset();

        bool committed = false;
        try
        {
            _modelLoadMs         = 0;
            _primeMs             = 0;
            _hotkeySw            = null;
            _recordingSw         = null;
            _recordDrainDuration = System.TimeSpan.Zero;
            _stopToPipelineSw    = null;
            _stopTimestamp       = 0;

            _idleTimer?.Change(Timeout.Infinite, Timeout.Infinite);

            InitializeRunCancellation();
            _worker = new Thread(() => AudioRecoveryWorkerRun(audio, done))
            {
                IsBackground = true,
                Name = "TranscriptionEngine.RecoveryWorker",
            };
            _worker.Start();

            committed = true;
            return ToggleResult.Started;
        }
        finally
        {
            if (!committed)
            {
                DiscardUnstartedRunCancellation();
                RollbackToIdle();
            }
        }
    }

    private void AudioRecoveryWorkerRun(float[] audio, TaskCompletionSource<RecoveredTake> done)
    {
        using var activity = TranscriptionActivityScope.Open();
        CancellationTokenSource recordCts = _recordCts
            ?? throw new InvalidOperationException("Recovery cancellation was not published before worker start.");
        CancellationTokenSource drainCts = _drainCts
            ?? throw new InvalidOperationException("Recovery drain cancellation was not published before worker start.");

        Task<bool> primeTask = Task.FromResult(true);
        var result = new RecoveredTake(RecoveredTakeStatus.Failed);
        DeckleWhispSource.Log.WorkerStarted("recovery");

        try
        {
            primeTask = BeginPrime(drainCts.Token);

            _transcriptionId = Guid.NewGuid().ToString("N");
            BeginTake(TakeKinds.AudioRecovery);

            result = TranscribeRecoveredAudioAsync(audio, primeTask, drainCts.Token)
                .GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            EndTake(TakeOutcomes.Abandoned, TakeEndReasons.Cancelled);
        }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.PipelineCrashed(ExceptionTypeName.Of(ex), ex.Message);
            EndTake(TakeOutcomes.Failed, TakeEndReasons.PipelineCrashed);
        }
        finally
        {
            try
            {
                try { RaiseFinished(TranscriptionOutcome.None); }
                finally { SettleWorkerToIdle("recovery", primeTask, recordCts, drainCts); }
            }
            finally
            {
                done.TrySetResult(result);
            }
        }
    }

    private async Task<RecoveredTake> TranscribeRecoveredAudioAsync(
        float[] audio, Task<bool> primeTask, CancellationToken cancellationToken)
    {
        var failed = new RecoveredTake(RecoveredTakeStatus.Failed);

        if (Interlocked.CompareExchange(
                ref _state,
                (int)PipelineState.Transcribing,
                (int)PipelineState.Starting)
            != (int)PipelineState.Starting)
        {
            DeckleWhispSource.Log.TranscribeSkipped(((PipelineState)Volatile.Read(ref _state)).ToString());
            EndTake(TakeOutcomes.None, TakeEndReasons.StateLost);
            return failed;
        }

        RaiseStatus(StatusPhase.Transcribing, Loc.Get("Status_Transcribing"));

        if (audio.Length == 0)
        {
            EndTake(TakeOutcomes.None, TakeEndReasons.EmptyAudio);
            return new RecoveredTake(RecoveredTakeStatus.NoText);
        }

        bool primed = await AwaitPrime(primeTask, "during_recovery").ConfigureAwait(false);
        if (!primed && ReadPrimeFailure() == PrimeFailure.TestFailed)
        {
            EmitUserFeedback(FB_ERROR,
                Loc.Get("Engine_TranscriptionUnavailable_Title"),
                Loc.Get("Engine_RecoveryUnavailable_Body"),
                FB_REPLACEMENT);
            EndTake(TakeOutcomes.Failed, TakeEndReasons.TranscriptionUnavailable);
            return failed;
        }

        if (!primed || !_backend.IsModelLoaded)
        {
            EndTake(TakeOutcomes.Failed, TakeEndReasons.ModelNotReady);
            return failed;
        }

        var policy = new SegmentedTranscriptionPolicy(
            ApplyPreprocessing: true,
            RejectIncompleteResults: true);
        SegmentedTranscriptionSession<StreamingConsumeResult> session =
            StartSegmentedTranscription(policy, cancellationToken, primeTask);

        Exception? pushError = null;
        try
        {
            PushDecodedAudio(session, audio);
        }
        catch (Exception ex)
        {
            pushError = ex;
        }
        finally
        {
            session.Complete();
        }

        StreamingConsumeResult consumed =
            await session.Completion.ConfigureAwait(false);
        if (pushError is not null)
            throw pushError;

        if (consumed.Incomplete)
        {
            EndTake(TakeOutcomes.Failed, TakeEndReasons.Incomplete);
            return failed;
        }

        string text = consumed.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            EndTake(TakeOutcomes.None, TakeEndReasons.NoText);
            return new RecoveredTake(RecoveredTakeStatus.NoText);
        }

        if (!CopyToClipboard(text))
        {
            EndTake(TakeOutcomes.Failed, TakeEndReasons.CopyFailed);
            return failed;
        }

        EndTake(TakeOutcomes.ClipboardOnly, TakeEndReasons.Delivered);
        return new RecoveredTake(RecoveredTakeStatus.Delivered, text.Length);
    }
}
