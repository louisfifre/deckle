using System.Diagnostics;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Lighting;
using Deckle.Vision;

namespace Deckle.Lighting.Ambient;

public sealed partial class AmbientEngine
{
    private const int FrameProcessingIncidentDelayMs = 1_000;
    private const int FrameProcessingFatalDelayMs = 5_000;
    private const int FrameProcessingGapCapMs = 250;

    private void OnFrameArrived(CapturedFrame frame)
    {
        EnsureFrameProcessingEpisodeSession();

        var sampler = _sampler ?? EnsureSampler(_capture);
        if (sampler is null) return;

        if (sampler.Process(frame))
        {
            NoteFrameSampled();
            CompleteFrameProcessingEpisode();
        }
        else
        {
            RecordFrameProcessingFailure(
                "sampler_failed", sampler.LastFailure, Stopwatch.GetTimestamp());
        }
    }

    private void OnFrameWaitTimedOut() => _sampler?.CompletePending();

    private void OnFrameProcessingFailed()
    {
        EnsureFrameProcessingEpisodeSession();
        RecordFrameProcessingFailure(
            "capture_failed", _capture?.LastFrameFailure, Stopwatch.GetTimestamp());
    }

    private void EnsureFrameProcessingEpisodeSession()
    {
        var capture = _capture;
        if (ReferenceEquals(_frameProcessingEpisodeCapture, capture)) return;

        _frameProcessingEpisodeCapture = capture;
        ResetFrameProcessingEpisode();
        Interlocked.Exchange(ref _frameProcessingStopRequested, 0);
    }

    internal void RecordFrameProcessingFailure(string reason, FrameFailure? failure, long now)
    {
        FrameFailure cause = failure ?? FrameFailure.Unknown;
        if (_frameProcessingLastFailureTicks != 0)
        {
            long gapTicks = now - _frameProcessingLastFailureTicks;
            long gapCapTicks = Stopwatch.Frequency * FrameProcessingGapCapMs / 1000L;
            _frameProcessingActiveFailureTicks += Math.Min(gapTicks, gapCapTicks);
        }

        _frameProcessingLastFailureTicks = now;
        _frameProcessingFailures++;

        long activeFailureMs = _frameProcessingActiveFailureTicks
            * 1000L / Stopwatch.Frequency;
        if (!_frameProcessingIncidentOpen
            && activeFailureMs >= FrameProcessingIncidentDelayMs)
        {
            _frameProcessingIncidentOpen = true;
            DeckleAmbientSource.Log.FrameProcessingIncidentOpened(
                reason, _frameProcessingFailures,
                cause.Stage, cause.Hr, cause.ExType, cause.ExMessage);
            DeckleAmbientSource.Log.FrameProcessingEpisodeDetail(
                "opened", _frameProcessingFailures, activeFailureMs);
        }

        if (_frameProcessingIncidentOpen
            && activeFailureMs >= FrameProcessingIncidentDelayMs + FrameProcessingFatalDelayMs
            && Interlocked.Exchange(ref _frameProcessingStopRequested, 1) == 0)
        {
            DeckleAmbientSource.Log.FrameProcessingEpisodeDetail(
                "abandoned", _frameProcessingFailures, activeFailureMs);
            int failures = _frameProcessingFailures;
            AbortStartOrStop(
                "frame_processing_failed",
                () =>
                {
                    DeckleAmbientSource.Log.FrameProcessingFailed(
                        reason, failures,
                        cause.Stage, cause.Hr, cause.ExType, cause.ExMessage);
                    _frameProcessingIncidentEnded = true;
                });
        }
    }

    private void CompleteFrameProcessingEpisode()
    {
        if (Volatile.Read(ref _frameProcessingStopRequested) != 0) return;

        if (_frameProcessingIncidentOpen)
        {
            long activeFailureMs = _frameProcessingActiveFailureTicks
                * 1000L / Stopwatch.Frequency;
            DeckleAmbientSource.Log.FrameProcessingRecovered();
            DeckleAmbientSource.Log.FrameProcessingEpisodeDetail(
                "recovered", _frameProcessingFailures, activeFailureMs);
        }

        ResetFrameProcessingEpisode();
    }

    private void ResetFrameProcessingEpisode()
    {
        _frameProcessingLastFailureTicks = 0;
        _frameProcessingActiveFailureTicks = 0;
        _frameProcessingFailures = 0;
        _frameProcessingIncidentOpen = false;
        _frameProcessingIncidentEnded = false;
    }

    private void OnCaptureFormatChanged()
    {
        var capture = _capture;
        var device = capture?.Device;
        if (capture is null || device is null) return;

        FrameSampler fresh;
        try
        {
            fresh = new FrameSampler(
                device,
                capture.ContentSize,
                capture.ActiveFormat,
                capture.PeakLuminance);
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.SamplerRebuildFailed(ExceptionTypeName.Of(ex), ex.Message);
            return;
        }

        var superseded = Interlocked.Exchange(ref _sampler, fresh);

        DeckleAmbientSource.Log.SamplerRebuilt();
        DeckleAmbientSource.Log.SamplerRebuiltDetail(capture.IsHdrSession ? "HDR" : "SDR");

        if (superseded is not null)
        {
            _ = DisposeSupersededSamplerAsync(superseded);
        }
    }

    private static async Task DisposeSupersededSamplerAsync(FrameSampler sampler)
    {
        try { await sampler.DisposeAsync().ConfigureAwait(false); }
        catch (Exception ex)
        {
            ReportReleaseFailure("superseded_sampler", ex);
        }
    }

    private void OnCaptureStopped(string reason)
    {
        AbortStartOrStop("capture_lost", () => DeckleAmbientSource.Log.CaptureLost(reason));
    }
}
