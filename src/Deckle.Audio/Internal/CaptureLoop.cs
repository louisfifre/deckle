using System.Diagnostics;
using System.Diagnostics.Tracing;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Audio.Internal;

internal enum LoopExit
{
    StopRequested,
    CapHit,
    DeviceLost,
}

internal readonly record struct PumpResult(
    float[]     Pcm,
    long        TotalSamples,
    LoopExit    Exit,
    int         ReadsReceived,
    TimeSpan    DrainDuration,
    string?     ReleaseStage,
    int         ReleaseCode,
    int         LostCode);

internal static class CaptureLoop
{
    internal const int PollIntervalMs = 4;

    internal const double LagThresholdMs = 60.0;

    internal const int CapClockGraceSeconds = 2;

    private const int MaxFramesPerRead = 4800;

    public static PumpResult Pump(
        ICaptureEndpoint endpoint,
        IAudioRecordingHost host,
        List<float> rmsLog,
        Action<float>? audioLevelCallback,
        Action<CaptureFrame>? frameCallback,
        Action<CaptureLevel>? levelCallback,
        Action? onLowAudioDetected,
        string workId,
        CancellationToken ct,
        Action<int>? sleep = null)
    {
        sleep ??= Thread.Sleep;
        CaptureEndpointInfo info = endpoint.Info;
        int channels = info.Format.Channels;
        double msPerFrame = 1000.0 / info.Format.SampleRate;

        LowAudioTracker? lowAudio = host.RetainsAudio ? new LowAudioTracker(host.VoiceLevelDbfs) : null;
        var pipeline = new CapturePipeline(
            info.Format, host.RetainsAudio, rmsLog,
            audioLevelCallback, frameCallback, levelCallback,
            lowAudio,
            onLowAudio: () =>
            {
                DeckleAudioSource.Log.LowAudioDetected();
                DeckleAudioSource.Log.LowAudioDetectedDetail(
                    lowAudio!.RecordingMs, LowAudioTracker.NormalVoiceSustainedMs, lowAudio.VoiceLevelDbfs);
                onLowAudioDetected?.Invoke();
            });

        var buffer = new float[MaxFramesPerRead * channels];

        var dataClock = Stopwatch.StartNew();
        CaptureDataWatchdog dataWatchdog = default;

        int maxDurationSec = host.MaxRecordingDurationSeconds;
        bool capHit = false;
        int readsReceived = 0;

        CaptureAnomalyEpisode captureLagEpisode = default;
        int lagMaxBehindMs = 0;
        long recordedFrames = 0;

        long diagIterationCount = 0;
        long diagLastIterMs     = 0;
        int  diagLastIterGc0    = 0;
        int  diagLastIterGc1    = 0;
        int  diagLastIterGc2    = 0;
        long diagWaitMs         = 0;
        Stopwatch? diagWaitWatch = null;
        Stopwatch? diagIterWatch = null;

        int lostCode = 0;
        bool deviceLost = false;

        int DrainReady()
        {
            int total = 0;
            while (true)
            {
                int available = endpoint.Available();
                if (available < 0) return available;
                if (available == 0) return total;

                int frames = Math.Min(available, MaxFramesPerRead);
                int read = endpoint.Read(buffer.AsSpan(0, frames * channels), frames);
                if (read != 0) return read < 0 ? read : -read;

                readsReceived++;
                recordedFrames += frames;
                total += frames;
                pipeline.Accept(buffer.AsSpan(0, frames * channels), frames);
            }
        }

        while (!ct.IsCancellationRequested)
        {
            bool captureDetailEnabled = OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription,
                DeckleAudioSource.Log,
                EventLevel.Verbose,
                (EventKeywords)Keywords.Capture);

            int ready = endpoint.Available();
            if (ready < 0)
            {
                deviceLost = true;
                lostCode = ready;
                break;
            }

            if (ready == 0)
            {
                long idleMs = dataClock.ElapsedMilliseconds;
                if (dataWatchdog.ObserveIdle(idleMs) == CaptureAnomalyTransition.Opened)
                {
                    DeckleAudioSource.Log.NoAudioDataDetected(
                        "no_data", dataWatchdog.MsSinceData(idleMs),
                        info.Device.EndpointId, info.Device.Name);
                }

                if (maxDurationSec > 0 && idleMs >= (maxDurationSec + CapClockGraceSeconds) * 1000L)
                {
                    capHit = true;
                    DeckleAudioSource.Log.DurationCapReached();
                    DeckleAudioSource.Log.DurationCapReachedDetail(pipeline.Seconds, maxDurationSec);
                    break;
                }

                if (captureDetailEnabled) (diagWaitWatch ??= new Stopwatch()).Restart();
                sleep(PollIntervalMs);
                if (captureDetailEnabled) diagWaitMs = diagWaitWatch!.ElapsedMilliseconds;
                continue;
            }

            if (captureDetailEnabled)
            {
                (diagIterWatch ??= new Stopwatch()).Restart();
                diagIterationCount++;
            }

            int diagIterGc0 = captureDetailEnabled ? GC.CollectionCount(0) : 0;
            int diagIterGc1 = captureDetailEnabled ? GC.CollectionCount(1) : 0;
            int diagIterGc2 = captureDetailEnabled ? GC.CollectionCount(2) : 0;

            double behindMs = ready * msPerFrame;
            if (behindMs >= LagThresholdMs)
            {
                if ((int)behindMs > lagMaxBehindMs) lagMaxBehindMs = (int)behindMs;
                if (captureLagEpisode.ObserveFailure() == CaptureAnomalyTransition.Opened)
                {
                    DeckleAudioSource.Log.CaptureLagDetected((int)behindMs);
                    if (captureDetailEnabled)
                    {
                        DeckleAudioSource.Log.CaptureLagDetectedDetail(
                            (int)behindMs, diagIterationCount, diagWaitMs, diagLastIterMs,
                            diagLastIterGc0, diagLastIterGc1, diagLastIterGc2);
                    }
                }
            }
            else if (captureLagEpisode.ObserveSuccess() == CaptureAnomalyTransition.Recovered)
            {
                DeckleAudioSource.Log.CaptureLagRecovered();
            }

            int drained = DrainReady();
            if (drained < 0)
            {
                deviceLost = true;
                lostCode = drained;
                break;
            }

            long dataElapsedMs = dataClock.ElapsedMilliseconds;
            long gapMs = dataWatchdog.MsSinceData(dataElapsedMs);
            if (dataWatchdog.ObserveData(dataElapsedMs) == CaptureAnomalyTransition.Recovered)
                DeckleAudioSource.Log.AudioDataRecovered(gapMs);

            double curSec = pipeline.Seconds;
            if (maxDurationSec > 0 && curSec >= maxDurationSec)
            {
                capHit = true;
                DeckleAudioSource.Log.DurationCapReached();
                DeckleAudioSource.Log.DurationCapReachedDetail(curSec, maxDurationSec);
                break;
            }

            if (captureDetailEnabled)
            {
                diagLastIterMs  = diagIterWatch!.ElapsedMilliseconds;
                diagLastIterGc0 = GC.CollectionCount(0) - diagIterGc0;
                diagLastIterGc1 = GC.CollectionCount(1) - diagIterGc1;
                diagLastIterGc2 = GC.CollectionCount(2) - diagIterGc2;
            }
            else
            {
                diagLastIterMs = 0;
                diagLastIterGc0 = 0;
                diagLastIterGc1 = 0;
                diagLastIterGc2 = 0;
            }
        }

        dataWatchdog.Close(dataClock.ElapsedMilliseconds);
        int recordingMs = (int)(recordedFrames * msPerFrame);

        if (dataWatchdog.Stalls > 0 || captureLagEpisode.Occurrences > 0)
        {
            DeckleAudioSource.Log.RecordingAnomaliesSummary(
                dataWatchdog.Stalls, dataWatchdog.LongestGapMs, dataWatchdog.Recovered,
                captureLagEpisode.Occurrences, captureLagEpisode.Recovered,
                lagMaxBehindMs, recordingMs, workId);
        }

        var drainSw = Stopwatch.StartNew();

        long framesBeforeTail = recordedFrames;
        int readsBeforeTail = readsReceived;
        if (!deviceLost && !capHit) DrainReady();

        string? releaseStage = null;
        int releaseCode = 0;
        if (!deviceLost)
        {
            int stopCode = endpoint.Stop();
            if (stopCode != 0)
            {
                releaseStage = "stop";
                releaseCode = stopCode;
            }
        }

        pipeline.Finish();

        drainSw.Stop();
        DeckleAudioSource.Log.CaptureDrainDetail(
            drainSw.ElapsedMilliseconds,
            (int)((recordedFrames - framesBeforeTail) * msPerFrame),
            readsReceived - readsBeforeTail);

        return new PumpResult(
            Pcm:           pipeline.ToArray(),
            TotalSamples:  pipeline.SampleCount,
            Exit:          deviceLost ? LoopExit.DeviceLost : capHit ? LoopExit.CapHit : LoopExit.StopRequested,
            ReadsReceived: readsReceived,
            DrainDuration: drainSw.Elapsed,
            ReleaseStage:  releaseStage,
            ReleaseCode:   releaseCode,
            LostCode:      lostCode);
    }
}
