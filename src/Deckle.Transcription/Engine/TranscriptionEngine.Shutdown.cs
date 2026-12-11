using System.Diagnostics;

namespace Deckle.Transcription;

public enum DrainResult { NothingInFlight, Finished, TimedOut }

public sealed partial class TranscriptionEngine
{
    private volatile bool _finishing;

    private const int FINISH_POLL_MS = 25;

    public DrainResult FinishInFlightWork(string workId, TimeSpan bound)
    {
        PipelineState first;
        lock (_lifecycleLock)
        {
            if (_disposed) return DrainResult.NothingInFlight;
            _finishing = true;
            first = (PipelineState)Volatile.Read(ref _state);
        }
        if (first == PipelineState.Idle) return DrainResult.NothingInFlight;

        DeckleWhispSource.Log.ShutdownDrainStarted(workId, first.ToString(), (int)bound.TotalMilliseconds);
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            if ((PipelineState)Volatile.Read(ref _state) == PipelineState.Recording)
                RequestToggle();

            if (_idleEvent.Wait(FINISH_POLL_MS)
                || (PipelineState)Volatile.Read(ref _state) == PipelineState.Disposed)
            {
                DeckleWhispSource.Log.ShutdownDrainFinished(workId, stopwatch.ElapsedMilliseconds);
                return DrainResult.Finished;
            }

            if (stopwatch.Elapsed >= bound)
            {
                DeckleWhispSource.Log.ShutdownDrainTimedOut(
                    workId,
                    ((PipelineState)Volatile.Read(ref _state)).ToString(),
                    stopwatch.ElapsedMilliseconds);
                return DrainResult.TimedOut;
            }
        }
    }
}
