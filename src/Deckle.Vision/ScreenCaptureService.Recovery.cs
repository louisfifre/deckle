using System.Diagnostics;
using System.Diagnostics.Tracing;
using Windows.Graphics.DirectX;
using Deckle.Diagnostics;

namespace Deckle.Vision;

public sealed partial class ScreenCaptureService
{
    private static DirectXPixelFormat MapDxgiFormat(uint dxgiFormat)
        => dxgiFormat == ScreenCaptureInterop.DXGI_FORMAT_R16G16B16A16_FLOAT
            ? DirectXPixelFormat.R16G16B16A16Float
            : DirectXPixelFormat.B8G8R8A8UIntNormalized;

    private bool TryRecreateDuplication(
        CancellationToken ct, CaptureIncidents incidents, out string abandonReason)
    {
        abandonReason = CaptureStopReasons.Requested;
        int attempt = 0;
        while (!ct.IsCancellationRequested && _duplicationPtr == 0)
        {
            attempt++;
            bool formatChanged;
            bool sizeChanged;
            uint oldDxgiFormat;
            try
            {
                // Detect HDR with a fresh DXGI factory: one created before a mode change reports a stale colour space.
                var hdr = ScreenCaptureInterop.DetectHdrState(_hmon);
                _isHdrSession  = hdr.IsHdr;
                _peakLuminance = hdr.PeakLuminance;

                uint[] formatList = _isHdrSession ? HdrFormats : SdrFormats;
                _duplicationPtr = ScreenCaptureInterop.DuplicateOutput1(
                    _output5Ptr, _d3dDevicePtr, formatList);

                var desc = ScreenCaptureInterop.GetDuplicationDesc(_duplicationPtr);
                var newSize = new Windows.Graphics.SizeInt32
                {
                    Width  = (int)desc.ModeDesc.Width,
                    Height = (int)desc.ModeDesc.Height,
                };

                oldDxgiFormat = _activeDxgiFormat;
                uint newDxgiFormat = desc.ModeDesc.Format;
                formatChanged = newDxgiFormat != oldDxgiFormat;
                sizeChanged = newSize.Width != _lastSize.Width
                           || newSize.Height != _lastSize.Height;

                _activeDxgiFormat = newDxgiFormat;
                _activeFormat = MapDxgiFormat(newDxgiFormat);

                if (sizeChanged)
                {
                    DeckleVisionSource.Log.DuplicationResizeDetected(
                        _lastSize.Width, _lastSize.Height, newSize.Width, newSize.Height);
                    _lastSize = newSize;
                }

                bool resourceDetailOpen = OperationalLogAdmission.IsScopedDetailEnabled(
                    OperationalLogActivity.Ambient,
                    DeckleResourceSource.Log,
                    EventLevel.Verbose,
                    (EventKeywords)Keywords.Resource);
                _duplicationAcquiredTicks = resourceDetailOpen ? Stopwatch.GetTimestamp() : 0;
                if (resourceDetailOpen)
                {
                    DeckleResourceSource.Log.ResourceAcquired(
                        "duplication-output", (long)_duplicationPtr, 0, "capture-loop");
                }

                DeckleVisionSource.Log.DuplicationRecreated(
                    attempt, _lastSize.Width, _lastSize.Height);

                if (incidents.RecreateOpen)
                {
                    DeckleVisionSource.Log.DuplicationRecreateRecovered();
                    DeckleVisionSource.Log.DuplicationRecreateEpisodeDetail(
                        "recovered", attempt - 1,
                        incidents.RecreateElapsedMs(Stopwatch.GetTimestamp()));
                }
                incidents.RecreateEnded();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (_duplicationPtr != 0)
                {
                    ReleaseDuplicationForRecreate();
                }

                bool detailOpen = OperationalLogAdmission.IsScopedDetailEnabled(
                    OperationalLogActivity.Ambient,
                    DeckleVisionSource.Log,
                    EventLevel.Verbose,
                    (EventKeywords)Keywords.Capture);
                incidents.RecreateFailed(attempt, Stopwatch.GetTimestamp());

                bool fatalDevice = IsFatalDeviceFailure(ex.HResult);
                bool expected = IsExpectedRecreateFailure(ex.HResult);

                if (!fatalDevice && attempt == 2)
                {
                    DeckleVisionSource.Log.DuplicationRecreateAttemptFailed(
                        attempt, ex.HResult, ExceptionTypeName.Of(ex), ex.Message);
                    incidents.RecreateOpened();
                }

                if (detailOpen)
                {
                    DeckleVisionSource.Log.DuplicationRecreateAttemptFailedDetail(
                        attempt, ExceptionTypeName.Of(ex), ex.Message);
                }

                if (fatalDevice || (!expected && attempt >= MaxUnexpectedRecreateAttempts))
                {
                    if (fatalDevice)
                    {
                        DeckleVisionSource.Log.DeviceLost(ex.HResult);
                        abandonReason = CaptureStopReasons.DeviceLost;
                    }
                    else
                    {
                        DeckleVisionSource.Log.DuplicationRecreateAbandoned(
                            attempt, ex.HResult, ExceptionTypeName.Of(ex), ex.Message);
                        abandonReason = CaptureStopReasons.RecreateAbandoned;
                    }

                    if (incidents.RecreateOpen)
                    {
                        DeckleVisionSource.Log.DuplicationRecreateEpisodeDetail(
                            "abandoned", attempt,
                            incidents.RecreateElapsedMs(Stopwatch.GetTimestamp()));
                    }
                    incidents.RecreateEnded();
                    return false;
                }

                int backoffMs = attempt < MaxUnexpectedRecreateAttempts
                    ? RecreateInitialBackoffMs
                    : RecreateExtendedBackoffMs;
                try { Task.Delay(backoffMs, ct).Wait(ct); }
                catch (OperationCanceledException)
                {
                    long ageMs = _startTimestamp != 0
                        ? (Stopwatch.GetTimestamp() - _startTimestamp) * 1000 / Stopwatch.Frequency
                        : -1;
                    DeckleCancellationSource.Log.OperationCancelled(
                        CancelledOperations.VisionCapture, CancellationReasons.Upstream, (int)ageMs);
                    return false;
                }
                continue;
            }

            if (formatChanged)
            {
                DeckleVisionSource.Log.CaptureFormatRenegotiated();
                DeckleVisionSource.Log.CaptureFormatRenegotiatedDetail(
                    MapDxgiFormat(oldDxgiFormat).ToString(),
                    _activeFormat.ToString(),
                    _isHdrSession ? "on" : "off",
                    _peakLuminance,
                    _lastSize.Width, _lastSize.Height, attempt);
            }

            if (formatChanged || sizeChanged)
            {
                try
                {
                    FormatChanged?.Invoke();
                }
                catch (Exception ex)
                {
                    DeckleVisionSource.Log.SubscriberThrew(
                        "format_changed", ExceptionTypeName.Of(ex), ex.Message);
                }
            }
            return true;
        }

        return _duplicationPtr != 0;
    }

    private static bool IsFatalDeviceFailure(int hr)
        => hr == ScreenCaptureInterop.DXGI_ERROR_DEVICE_REMOVED
        || hr == ScreenCaptureInterop.DXGI_ERROR_DEVICE_HUNG;

    private static bool IsExpectedRecreateFailure(int hr)
        => hr == ScreenCaptureInterop.DXGI_ERROR_ACCESS_LOST
        || hr == ScreenCaptureInterop.DXGI_ERROR_ACCESS_DENIED
        || hr == ScreenCaptureInterop.DXGI_ERROR_SESSION_DISCONNECTED
        || hr == ScreenCaptureInterop.DXGI_ERROR_NOT_CURRENTLY_AVAILABLE
        || hr == ScreenCaptureInterop.DXGI_ERROR_INVALID_CALL
        || hr == ScreenCaptureInterop.DXGI_ERROR_UNSUPPORTED
        || hr == ScreenCaptureInterop.E_ACCESSDENIED;

}
