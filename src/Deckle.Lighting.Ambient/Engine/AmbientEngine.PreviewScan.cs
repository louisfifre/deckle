using System.Diagnostics;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Vision;

namespace Deckle.Lighting.Ambient;

public sealed partial class AmbientEngine
{
    private readonly SemaphoreSlim _scanGate = new(1, 1);

    private static readonly TimeSpan ReleaseTimeLimit = TimeSpan.FromSeconds(6);
    private bool _scanning;
    private string _scanId = "";
    private long _scanStartTimestamp;

    public bool IsPreviewScanning => Volatile.Read(ref _scanning);

    public async Task<bool> StartPreviewScanAsync()
    {
        if (_disposed) return false;

        await _scanGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_scanning) return true;

            if (_disposed || IsRunning || _state != AmbientEngineState.Off || _capture is not null)
            {
                DeckleAmbientSource.Log.PreviewScanSkipped(_state.ToString());
                return false;
            }

            var ambient = _host.Ambient;
            string scanId = WorkId.Next();
            int rateHz = ChooseCaptureRateHz(scanId);
            DeckleAmbientSource.Log.PreviewScanStarting(scanId, rateHz);
            long startedAt = Stopwatch.GetTimestamp();

            var capture = new ScreenCaptureService(rateHz);
            AttachScanHandlers(capture);
            _capture = capture;
            StartFrameClock(startedAt);

            try
            {
                string? monitor = ambient.SelectedMonitorDeviceName;
                await Task.Run(() =>
                {
                    capture.Start(monitor);
                    EnsureSampler(capture);
                }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                DeckleAmbientSource.Log.PreviewScanStartFailed(scanId, ExceptionTypeName.Of(ex), ex.Message);
                await ReleaseScanDepsAsync().ConfigureAwait(false);
                return false;
            }

            _scanId = scanId;
            _scanStartTimestamp = startedAt;
            Volatile.Write(ref _scanning, true);
            return true;
        }
        finally
        {
            _scanGate.Release();
        }
    }

    public Task StopPreviewScanAsync(string reason = AmbientPreviewScanEndReasons.Closed)
        => EndPreviewScanAsync(reason);

    private async Task EndPreviewScanAsync(string reason)
    {
        await _scanGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!_scanning) return;
            Volatile.Write(ref _scanning, false);

            long frames = _capture?.FrameCount ?? 0;
            long firstFrameMs = FirstFrameMs();
            var (completed, failure) = await AmbientScanRelease
                .RunBoundedAsync(ReleaseScanDepsAsync, ReleaseTimeLimit).ConfigureAwait(false);
            if (!completed)
            {
                _capture = null;
                Interlocked.Exchange(ref _sampler, null);
                failure = new TimeoutException("The scan's release did not finish in time.");
            }

            double durationS = (Stopwatch.GetTimestamp() - _scanStartTimestamp) / (double)Stopwatch.Frequency;
            DeckleAmbientSource.Log.PreviewScanStopped(
                _scanId, reason, !completed ? "timed_out" : failure is null ? "completed" : "failed",
                durationS, frames, firstFrameMs,
                ExceptionTypeName.Of(failure, "none"), failure?.Message ?? "none");
        }
        finally
        {
            _scanGate.Release();
        }
    }

    private async Task<Exception?> ReleaseScanDepsAsync()
    {
        Exception? firstFailure = null;

        var capture = _capture;
        if (capture is not null)
        {
            DetachScanHandlers(capture);
            try { await Task.Run(capture.Dispose).ConfigureAwait(false); }
            catch (Exception ex) { firstFailure ??= ReportReleaseFailure("scan_capture", ex); }
            _capture = null;
        }

        var sampler = Interlocked.Exchange(ref _sampler, null);
        if (sampler is not null)
        {
            try { await sampler.DisposeAsync().ConfigureAwait(false); }
            catch (Exception ex) { firstFailure ??= ReportReleaseFailure("scan_sampler", ex); }
        }

        return firstFailure;
    }

    private void AttachScanHandlers(ScreenCaptureService capture)
    {
        capture.FrameArrived += OnScanFrameArrived;
        capture.FrameWaitTimedOut += OnFrameWaitTimedOut;
        capture.FrameProcessingFailed += OnFrameProcessingFailed;
        capture.Stopped += OnScanCaptureStopped;
        capture.FormatChanged += OnCaptureFormatChanged;
    }

    private void DetachScanHandlers(ScreenCaptureService capture)
    {
        capture.FrameArrived -= OnScanFrameArrived;
        capture.FrameWaitTimedOut -= OnFrameWaitTimedOut;
        capture.FrameProcessingFailed -= OnFrameProcessingFailed;
        capture.Stopped -= OnScanCaptureStopped;
        capture.FormatChanged -= OnCaptureFormatChanged;
    }

    private void OnScanFrameArrived(CapturedFrame frame)
    {
        _sampler?.SetExposureEv(_host.Ambient.ExposureEv);
        OnFrameArrived(frame);
    }

    private void OnScanCaptureStopped(string reason)
        => _ = Task.Run(() => EndPreviewScanAsync(AmbientPreviewScanEndReasons.CaptureLost));
}
