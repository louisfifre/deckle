using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using Deckle.Diagnostics;

namespace Deckle.Vision;

public sealed partial class ScreenCaptureService
{
    private void CaptureLoop(CancellationToken ct)
    {
        var pacer = new CapturePacer(_targetFrameRateHz, Stopwatch.Frequency);
        int invalidCallRecoveryAttempts = 0;
        long loopStartTicks = Stopwatch.GetTimestamp();
        bool failed = false;
        string exitReason = CaptureStopReasons.Requested;

        var incidents = new CaptureIncidents(AcquireFailureIncidentThreshold, Stopwatch.Frequency);

        long heartbeatWindowStartTicks = Stopwatch.GetTimestamp();
        int hbAcquired = 0;
        int hbDropped = 0;
        List<long>? hbAcquireDurationsUs = null;
        List<long>? hbSampleDurationsUs = null;

        bool gatesRead = false;
        long gatesReadTicks = 0;
        bool heartbeatGateOpen = false;
        bool resourceDetailOpen = false;
        bool captureDetailOpen = false;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (_duplicationPtr == 0)
                {
                    bool recreated = TryRecreateDuplication(ct, incidents, out string abandonReason);
                    if (ct.IsCancellationRequested) break;
                    if (!recreated)
                    {
                        failed = true;
                        exitReason = abandonReason;
                        break;
                    }
                }

                long iterationTicks = Stopwatch.GetTimestamp();
                if (!gatesRead
                    || (iterationTicks - gatesReadTicks) * 1000L / Stopwatch.Frequency >= AdmissionRefreshMs)
                {
                    heartbeatGateOpen = OperationalLogAdmission.IsScopedDetailEnabled(
                        OperationalLogActivity.Ambient,
                        DeckleVisionSource.Log,
                        EventLevel.Verbose,
                        (EventKeywords)Keywords.Heartbeat);
                    resourceDetailOpen = OperationalLogAdmission.IsScopedDetailEnabled(
                        OperationalLogActivity.Ambient,
                        DeckleResourceSource.Log,
                        EventLevel.Verbose,
                        (EventKeywords)Keywords.Resource);
                    captureDetailOpen = OperationalLogAdmission.IsScopedDetailEnabled(
                        OperationalLogActivity.Ambient,
                        DeckleVisionSource.Log,
                        EventLevel.Verbose,
                        (EventKeywords)Keywords.Capture);
                    gatesReadTicks = iterationTicks;
                    gatesRead = true;
                }

                if (heartbeatGateOpen)
                {
                    EmitHeartbeatIfDue(
                        ref heartbeatWindowStartTicks, ref hbAcquired, ref hbDropped,
                        hbAcquireDurationsUs ??= new List<long>(320),
                        hbSampleDurationsUs ??= new List<long>(320));
                }
                else
                {
                    hbAcquired = 0;
                    hbDropped = 0;
                    hbAcquireDurationsUs?.Clear();
                    hbSampleDurationsUs?.Clear();
                    heartbeatWindowStartTicks = iterationTicks;
                }

                long acquireStartTicks = heartbeatGateOpen ? Stopwatch.GetTimestamp() : 0;

                int hr = ScreenCaptureInterop.AcquireNextFrame(
                    _duplicationPtr,
                    AcquireTimeoutMs,
                    out var frameInfo,
                    out nint desktopResourcePtr);

                if (hr == ScreenCaptureInterop.DXGI_ERROR_WAIT_TIMEOUT)
                {
                    long timeoutTicks = Stopwatch.GetTimestamp();
                    incidents.AcquireReadable(timeoutTicks);
                    incidents.Healthy(timeoutTicks);
                    try
                    {
                        FrameWaitTimedOut?.Invoke();
                    }
                    catch (Exception ex)
                    {
                        Volatile.Write(ref _lastFrameFailure, new FrameFailure(
                            "frame_consumer", ex.HResult, ExceptionTypeName.Of(ex), ex.Message));
                        if (captureDetailOpen)
                        {
                            DeckleVisionSource.Log.FrameConsumerThrewDetail(
                                ExceptionTypeName.Of(ex), ex.Message);
                        }
                    }
                    continue;
                }

                if (hr == ScreenCaptureInterop.DXGI_ERROR_ACCESS_LOST)
                {
                    invalidCallRecoveryAttempts = 0;
                    DeckleVisionSource.Log.AccessLostRecovering();
                    incidents.AccessLost(CaptureLossCauses.AccessLost, Stopwatch.GetTimestamp());
                    ReleaseDuplicationForRecreate();
                    continue;
                }

                if (hr == ScreenCaptureInterop.DXGI_ERROR_ACCESS_DENIED ||
                    hr == ScreenCaptureInterop.DXGI_ERROR_SESSION_DISCONNECTED)
                {
                    invalidCallRecoveryAttempts = 0;
                    DeckleVisionSource.Log.SecureDesktopRecovering(hr);
                    incidents.AccessLost(CaptureLossCauses.SecureDesktop, Stopwatch.GetTimestamp());
                    ReleaseDuplicationForRecreate();
                    continue;
                }

                if (hr == ScreenCaptureInterop.DXGI_ERROR_INVALID_CALL)
                {
                    invalidCallRecoveryAttempts++;
                    // AcquireNextFrame returns INVALID_CALL while the previous frame is owned; release it, or recreate the duplication if none.
                    DeckleVisionSource.Log.AcquireFrameFailed(hr, 0);
                    if (invalidCallRecoveryAttempts >= MaxInvalidCallRecoveryAttempts)
                    {
                        DeckleVisionSource.Log.FrameOwnershipRecoveryAbandoned(
                            invalidCallRecoveryAttempts, MaxInvalidCallRecoveryAttempts, hr);
                        failed = true;
                        exitReason = CaptureStopReasons.FrameOwnershipAbandoned;
                        break;
                    }

                    int releaseHr = ScreenCaptureInterop.ReleaseFrame(_duplicationPtr);
                    if (releaseHr == 0)
                    {
                        continue;
                    }

                    if (releaseHr != ScreenCaptureInterop.DXGI_ERROR_INVALID_CALL)
                    {
                        DeckleVisionSource.Log.ReleaseFrameNonZero(releaseHr);
                    }

                    ReleaseDuplicationForRecreate();
                    continue;
                }

                if (hr == ScreenCaptureInterop.DXGI_ERROR_DEVICE_REMOVED ||
                    hr == ScreenCaptureInterop.DXGI_ERROR_DEVICE_HUNG)
                {
                    DeckleVisionSource.Log.DeviceLost(hr);
                    failed = true;
                    exitReason = CaptureStopReasons.DeviceLost;
                    break;
                }

                if (hr != 0)
                {
                    invalidCallRecoveryAttempts = 0;
                    DeckleVisionSource.Log.AcquireFrameFailed(hr, ErrorBackoffMs);
                    incidents.AcquireFailed(hr, Stopwatch.GetTimestamp());
                    if (desktopResourcePtr != 0) Marshal.Release(desktopResourcePtr);
                    try { Task.Delay(ErrorBackoffMs, ct).Wait(ct); }
                    catch (OperationCanceledException)
                    {
                        long ageMs = _startTimestamp != 0
                            ? (Stopwatch.GetTimestamp() - _startTimestamp) * 1000 / Stopwatch.Frequency
                            : -1;
                        DeckleCancellationSource.Log.OperationCancelled(
                            CancelledOperations.VisionCapture, CancellationReasons.Upstream, (int)ageMs);
                        break;
                    }
                    continue;
                }

                long readableTicks = Stopwatch.GetTimestamp();
                incidents.AcquireReadable(readableTicks);
                incidents.Healthy(readableTicks);

                invalidCallRecoveryAttempts = 0;
                bool delivered = false;
                long sampleDurationUs = 0;
                try
                {
                    long now = Stopwatch.GetTimestamp();
                    if (!pacer.TryAdmit(now))
                    {
                        continue;
                    }

                    nint texturePtr = 0;
                    try
                    {
                        texturePtr = ScreenCaptureInterop.QueryD3D11Texture(desktopResourcePtr);
                    }
                    catch (Exception ex)
                    {
                        Volatile.Write(ref _lastFrameFailure, new FrameFailure(
                            "texture_query", ex.HResult, ExceptionTypeName.Of(ex), ex.Message));
                        if (captureDetailOpen)
                        {
                            DeckleVisionSource.Log.TextureQueryFailedDetail(
                                ExceptionTypeName.Of(ex), ex.Message);
                        }
                        NotifyFrameProcessingFailed();
                        continue;
                    }

                    long textureAcquiredTicks = 0;
                    if (resourceDetailOpen)
                    {
                        int bytesPerPixel = _activeDxgiFormat == ScreenCaptureInterop.DXGI_FORMAT_R16G16B16A16_FLOAT ? 8 : 4;
                        int textureSizeBytes = _lastSize.Width * _lastSize.Height * bytesPerPixel;
                        textureAcquiredTicks = Stopwatch.GetTimestamp();
                        DeckleResourceSource.Log.ResourceAcquired(
                            "d3d11-texture", (long)texturePtr, textureSizeBytes, "capture-loop");
                    }

                    try
                    {
                        Interlocked.Increment(ref _frameCount);

                        var capturedFrame = new CapturedFrame(
                            texturePtr:     texturePtr,
                            width:          _lastSize.Width,
                            height:         _lastSize.Height,
                            timestampTicks: now);

                        long sampleStartTicks = heartbeatGateOpen ? Stopwatch.GetTimestamp() : 0;
                        try
                        {
                            FrameArrived?.Invoke(capturedFrame);
                            delivered = true;
                        }
                        catch (Exception ex)
                        {
                            Volatile.Write(ref _lastFrameFailure, new FrameFailure(
                                "frame_consumer", ex.HResult, ExceptionTypeName.Of(ex), ex.Message));
                            if (captureDetailOpen)
                            {
                                DeckleVisionSource.Log.FrameConsumerThrewDetail(
                                    ExceptionTypeName.Of(ex), ex.Message);
                            }
                            NotifyFrameProcessingFailed();
                        }
                        if (heartbeatGateOpen)
                        {
                            long sampleEndTicks = Stopwatch.GetTimestamp();
                            sampleDurationUs = (sampleEndTicks - sampleStartTicks) * 1_000_000L / Stopwatch.Frequency;
                        }
                    }
                    finally
                    {
                        if (texturePtr != 0)
                        {
                            long releasedTextureHandle = resourceDetailOpen ? (long)texturePtr : 0;
                            int textureAgeMs = resourceDetailOpen
                                ? (int)((Stopwatch.GetTimestamp() - textureAcquiredTicks)
                                    * 1000L / Stopwatch.Frequency)
                                : 0;
                            Marshal.Release(texturePtr);
                            if (resourceDetailOpen)
                            {
                                DeckleResourceSource.Log.ResourceReleased(
                                    "d3d11-texture", releasedTextureHandle, textureAgeMs, "capture-loop");
                            }
                        }
                    }
                }
                finally
                {
                    if (desktopResourcePtr != 0) Marshal.Release(desktopResourcePtr);
                    int releaseHr = ScreenCaptureInterop.ReleaseFrame(_duplicationPtr);
                    if (releaseHr != 0 && releaseHr != ScreenCaptureInterop.DXGI_ERROR_INVALID_CALL)
                    {
                        DeckleVisionSource.Log.ReleaseFrameNonZero(releaseHr);
                    }

                    if (heartbeatGateOpen)
                    {
                        long acquireEndTicks = Stopwatch.GetTimestamp();
                        long acquireDurationUs = (acquireEndTicks - acquireStartTicks) * 1_000_000L / Stopwatch.Frequency;
                        (hbAcquireDurationsUs ??= new List<long>(320)).Add(acquireDurationUs);
                        if (delivered)
                        {
                            (hbSampleDurationsUs ??= new List<long>(320)).Add(sampleDurationUs);
                        }
                        hbAcquired++;
                        if (!delivered) hbDropped++;
                    }
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            failed = true;
            exitReason = CaptureStopReasons.LoopCrashed;
            DeckleVisionSource.Log.CaptureLoopCrashed(ex.HResult, ExceptionTypeName.Of(ex), ex.Message);
        }
        finally
        {
            if (!failed) exitReason = CaptureStopReasons.Requested;
            _loopExitReason = exitReason;
            incidents.AbandonOpen(Stopwatch.GetTimestamp());
            DeckleVisionSource.Log.CaptureLoopEnded(
                failed ? "failed" : "cancelled",
                exitReason,
                Interlocked.Read(ref _frameCount),
                (Stopwatch.GetTimestamp() - loopStartTicks) * 1000L / Stopwatch.Frequency);

            if (!ct.IsCancellationRequested)
            {
                IsRunning = false;
                try
                {
                    Stopped?.Invoke(exitReason);
                }
                catch (Exception ex)
                {
                    DeckleVisionSource.Log.SubscriberThrew(
                        "stopped", ExceptionTypeName.Of(ex), ex.Message);
                }
            }
        }
    }

    private void NotifyFrameProcessingFailed()
    {
        try
        {
            FrameProcessingFailed?.Invoke();
        }
        catch (Exception ex)
        {
            DeckleVisionSource.Log.FrameConsumerThrewDetail(
                ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private static void EmitHeartbeatIfDue(
        ref long windowStartTicks,
        ref int acquired,
        ref int dropped,
        List<long> acquireDurationsUs,
        List<long> sampleDurationsUs)
    {
        long now = Stopwatch.GetTimestamp();
        long elapsedMs = (now - windowStartTicks) * 1000L / Stopwatch.Frequency;
        if (elapsedMs < HeartbeatIntervalMs) return;

        long p50Acquire = 0, p95Acquire = 0;
        if (acquireDurationsUs.Count > 0)
        {
            acquireDurationsUs.Sort();
            int count = acquireDurationsUs.Count;
            p50Acquire = acquireDurationsUs[count / 2];
            p95Acquire = acquireDurationsUs[(int)(0.95 * count)];
        }

        long p50Sample = 0, p95Sample = 0;
        if (sampleDurationsUs.Count > 0)
        {
            sampleDurationsUs.Sort();
            int count = sampleDurationsUs.Count;
            p50Sample = sampleDurationsUs[count / 2];
            p95Sample = sampleDurationsUs[(int)(0.95 * count)];
        }

        DeckleVisionSource.Log.Heartbeat(
            (int)elapsedMs, acquired, dropped,
            p50Acquire, p95Acquire, p50Sample, p95Sample);

        windowStartTicks = now;
        acquired = 0;
        dropped = 0;
        acquireDurationsUs.Clear();
        sampleDurationsUs.Clear();
    }

    private void ReleaseDuplicationForRecreate()
    {
        if (_duplicationPtr == 0) return;

        bool resourceDetailOpen = _duplicationAcquiredTicks != 0
            && OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Ambient,
                DeckleResourceSource.Log,
                EventLevel.Verbose,
                (EventKeywords)Keywords.Resource);
        long releasedHandle = resourceDetailOpen ? (long)_duplicationPtr : 0;
        int ageMs = resourceDetailOpen
            ? (int)((Stopwatch.GetTimestamp() - _duplicationAcquiredTicks)
                * 1000L / Stopwatch.Frequency)
            : 0;
        Marshal.Release(_duplicationPtr);
        _duplicationPtr = 0;
        _duplicationAcquiredTicks = 0;
        if (resourceDetailOpen)
        {
            DeckleResourceSource.Log.ResourceReleased(
                "duplication-output", releasedHandle, ageMs, "capture-loop");
        }
    }

}
