using System.Runtime.InteropServices;
using Deckle.Audio;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using System.Diagnostics.Tracing;
using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.Transcription;
using Deckle.Localization;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    public ToggleResult RequestToggle(string? rewriteProfileId = null)
    {
        if (_disposed) return ToggleResult.IgnoredDisposed;

        var current = (PipelineState)Volatile.Read(ref _state);
        if (current == PipelineState.Disposed) return ToggleResult.IgnoredDisposed;

        if (current == PipelineState.Recording)
        {
            if (Interlocked.CompareExchange(
                    ref _state,
                    (int)PipelineState.Stopping,
                    (int)PipelineState.Recording)
                != (int)PipelineState.Recording)
            {
                return ToggleResult.IgnoredBusy;
            }

            _stopToPipelineSw = System.Diagnostics.Stopwatch.StartNew();
            _stopTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();

            try { _recordCts?.Cancel(); }
            catch (ObjectDisposedException) { }
            return ToggleResult.Stopped;
        }

        if (current != PipelineState.Idle)
        {
            DeckleWhispSource.Log.HotkeyToggleIgnored(current.ToString());
            return ToggleResult.IgnoredBusy;
        }

        return TryStartFromIdle(rewriteProfileId);
    }

    private void StopLiveTakeAfterPrimeFailure()
    {
        string? reason = ReadPrimeFailure() switch
        {
            PrimeFailure.TestFailed => TakeEndReasons.TranscriptionUnavailable,
            PrimeFailure.ModelLoad  => TakeEndReasons.ModelNotLoaded,
            _                       => null,
        };
        if (reason is null) return;

        Volatile.Write(ref _selfStopReason, reason);
        Interlocked.CompareExchange(
            ref _state, (int)PipelineState.Stopping, (int)PipelineState.Recording);
        try { _recordCts?.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    public int EnqueueFileTranscriptions(IEnumerable<string> audioFilePaths)
    {
        if (_disposed) return 0;

        int added = _fileTranscriptionQueue.Enqueue(audioFilePaths);
        if (added > 0)
            TryConsumeNextFileTranscription();

        return added;
    }

    private void TryConsumeNextFileTranscription()
    {
        if (_disposed || IsBusy)
            return;

        _fileTranscriptionQueue.TryStartNext(
            TryStartFileTranscription);
    }

    private ToggleResult TryStartFileTranscription(FileTranscriptionBatch batch)
    {
        lock (_lifecycleLock)
            return TryStartFileTranscriptionLocked(batch);
    }

    private ToggleResult TryStartFileTranscriptionLocked(FileTranscriptionBatch batch)
    {
        if (_disposed || _finishing) return ToggleResult.IgnoredDisposed;

        if (Interlocked.CompareExchange(
                ref _state,
                (int)PipelineState.Starting,
                (int)PipelineState.Idle)
            != (int)PipelineState.Idle)
        {
            var current = (PipelineState)Volatile.Read(ref _state);
            if (current == PipelineState.Disposed) return ToggleResult.IgnoredDisposed;

            return ToggleResult.IgnoredBusy;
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

            _takeProfileId = null;

            _idleTimer?.Change(Timeout.Infinite, Timeout.Infinite);

            FileTranscriptionStarted?.Invoke();

            if (_disposed
                || Volatile.Read(ref _state) != (int)PipelineState.Starting)
                return ToggleResult.IgnoredDisposed;

            InitializeRunCancellation();
            _worker = new Thread(() => FileWorkerRun(batch))
            {
                IsBackground = true,
                Name = "TranscriptionEngine.FileWorker",
                Priority = ThreadPriority.AboveNormal,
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

    private ToggleResult TryStartFromIdle(string? rewriteProfileId)
    {
        lock (_lifecycleLock)
            return TryStartFromIdleLocked(rewriteProfileId);
    }

    private ToggleResult TryStartFromIdleLocked(string? rewriteProfileId)
    {
        if (_finishing) return ToggleResult.IgnoredDisposed;

        if (Interlocked.CompareExchange(
                ref _state,
                (int)PipelineState.Starting,
                (int)PipelineState.Idle)
            != (int)PipelineState.Idle)
        {
            return ToggleResult.IgnoredBusy;
        }

        _idleEvent.Reset();

        bool committed = false;
        try
        {
            _modelLoadMs = 0;
            _primeMs = 0;
            _hotkeySw = System.Diagnostics.Stopwatch.StartNew();
            _recordDrainDuration = System.TimeSpan.Zero;
            _stopToPipelineSw = null;
            _stopTimestamp = 0;

            var probe = _capture.Probe(_host.Audio.AudioInputEndpointId);
            if (!probe.Ok)
            {
                var (title, body) = LocalizeMicError(probe.Kind, probe.ErrorCode);
                OpenMicrophoneIncident("probe", probe.ErrorCode);
                EmitUserFeedback(FB_ERROR, title, body, FB_REPLACEMENT);
                return ToggleResult.IgnoredBusy;
            }

            _takeProfileId = rewriteProfileId;

            _idleTimer?.Change(Timeout.Infinite, Timeout.Infinite);

            if (Interlocked.CompareExchange(
                    ref _state,
                    (int)PipelineState.Recording,
                    (int)PipelineState.Starting)
                != (int)PipelineState.Starting)
            {
                DeckleWhispSource.Log.HotkeyStartingCASLost();
                return ToggleResult.IgnoredDisposed;
            }

            // Capture thread needs AboveNormal: a wait over the 200 ms ring (4 x 50 ms buffers) makes the driver drop audio.
            InitializeRunCancellation();
            _worker = new Thread(WorkerRun)
            {
                IsBackground = true,
                Name = "TranscriptionEngine.Worker",
                Priority = ThreadPriority.AboveNormal,
            };
            _worker.Start();

            committed = true;
            if (RunningRewrites is var running and > 0)
                DeckleWhispSource.Log.DictationStartedAlongsideRewrites(running);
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

    private void InitializeRunCancellation()
    {
        _recordCts = new CancellationTokenSource();
        _drainCts = new CancellationTokenSource();
    }

    private void DiscardUnstartedRunCancellation()
    {
        _recordCts?.Dispose();
        _recordCts = null;
        _drainCts?.Dispose();
        _drainCts = null;
    }

    private void RollbackToIdle()
    {
        if (Interlocked.CompareExchange(
                ref _state,
                (int)PipelineState.Idle,
                (int)PipelineState.Starting)
            != (int)PipelineState.Starting)
        {
            _idleEvent.Set();
            return;
        }
        _idleEvent.Set();
    }

    private void WorkerRun()
    {
        using var awake = _systemAwake.Hold();
        using var activity = TranscriptionActivityScope.Open();
        DeckleWhispSource.Log.WorkerStarted("dictation");
        CancellationTokenSource recordCts = _recordCts
            ?? throw new InvalidOperationException("Recording cancellation was not published before worker start.");
        CancellationTokenSource drainCts = _drainCts
            ?? throw new InvalidOperationException("Drain cancellation was not published before worker start.");

        Task<bool> primeTask = Task.FromResult(true);

        try
        {
            Volatile.Write(ref _selfStopReason, null);
            primeTask = BeginPrime(drainCts.Token);

            _transcriptionId = System.Guid.NewGuid().ToString("N");
            BeginTake(TakeKinds.Dictation);
            BeginTakeAudio();

            bool streaming = _host.Transcription.Streaming.Strategy == PipelineStrategyKind.Streaming;
            PipelineProduction? produced =
                (streaming
                    ? ProduceStreamingAsync(recordCts.Token, drainCts.Token, primeTask)
                    : ProduceMonolithicAsync(recordCts.Token, primeTask))
                .GetAwaiter().GetResult();

            if (produced is not null)
                FinalizeTranscription(produced.Value, TranscriptionDelivery.Dictation);
        }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.PipelineCrashed(ExceptionTypeName.Of(ex), ex.Message);
            EmitUserFeedback(FB_ERROR,
                Loc.Get("Engine_PipelineCrashed_Title"),
                Loc.Get("Engine_PipelineCrashed_Body"),
                FB_REPLACEMENT);
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.PipelineCrashed);
        }
        finally
        {
            SettleWorkerToIdle("dictation", primeTask, recordCts, drainCts);
        }
    }

    private void SettleWorkerToIdle(
        string worker,
        Task<bool> primeTask,
        CancellationTokenSource recordCts,
        CancellationTokenSource drainCts)
    {
        try { primeTask.GetAwaiter().GetResult(); }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.TeardownExceptionIgnored("prime_settle", ExceptionTypeName.Of(ex), ex.Message);
        }

        EndTake(TakeOutcomes.Abandoned, TakeEndReasons.WorkerExit);

        bool reachedIdle;
        lock (_lifecycleLock)
        {
            int prev;
            while (true)
            {
                prev = Volatile.Read(ref _state);
                if (prev == (int)PipelineState.Disposed) break;
                if (Interlocked.CompareExchange(
                        ref _state, (int)PipelineState.Idle, prev) == prev)
                {
                    break;
                }
            }
            reachedIdle = prev != (int)PipelineState.Disposed;
            _worker = null;

            recordCts.Dispose();
            if (ReferenceEquals(_recordCts, recordCts))
                _recordCts = null;

            drainCts.Dispose();
            if (ReferenceEquals(_drainCts, drainCts))
                _drainCts = null;

            if (reachedIdle && _backend.IsModelLoaded)
                ResetIdleTimer();

            _idleEvent.Set();
            DeckleWhispSource.Log.WorkerStopped(worker, reachedIdle);
            if (reachedIdle)
                RaiseStatus(StatusPhase.Ready, Loc.Get("Status_Ready"));
        }
        if (reachedIdle)
        {
            TryConsumeNextFileTranscription();
        }
    }

    private void OnCaptureStarted()
    {
        CloseMicrophoneIncident();
        _hotkeySw?.Stop();
        _recordingSw = System.Diagnostics.Stopwatch.StartNew();
        RaiseStatus(StatusPhase.Recording, Loc.Get("Status_Recording"));
    }

}
