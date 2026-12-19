using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Vision;

[EventSource(Name = "Deckle-Vision")]
public sealed partial class DeckleVisionSource : DeckleEventSource
{
    public static readonly DeckleVisionSource Log = new();

    private DeckleVisionSource() { }

    public const int EvtScreenCaptureStarting           = 1;
    public const int EvtCaptureSessionConfigured        = 2;
    public const int EvtTargetMonitorResolved           = 6;
    public const int EvtScreenCaptureStoppedDetail      = 10;
    public const int EvtAccessLostRecovering            = 11;
    public const int EvtAcquireFrameFailed              = 13;
    public const int EvtReleaseFrameNonZero             = 16;
    public const int EvtDuplicationResizeDetected       = 18;
    public const int EvtDuplicationRecreated            = 19;
    public const int EvtSamplerInitialized              = 21;
    public const int EvtSecureDesktopRecovering         = 24;
    public const int EvtHeartbeat                       = 25;
    public const int EvtCaptureFormatRenegotiated       = 26;
    public const int EvtCaptureFormatRenegotiatedDetail = 27;

    // Event IDs are public in the ETW manifest: append new ones, never reuse an id after deleting an event.
    public const int EvtSamplerMapFailedDetail          = 33;
    public const int EvtDuplicationRecreateRecovered     = 37;
    public const int EvtDuplicationRecreateEpisodeDetail = 38;
    public const int EvtScreenCaptureStarted            = 40;
    public const int EvtCaptureStartFailed              = 41;
    public const int EvtCaptureLoopWaitFailed           = 42;
    public const int EvtScreenCaptureStopped            = 43;
    public const int EvtDeviceLost                      = 44;
    public const int EvtDuplicationRecreateAttemptFailed = 45;
    public const int EvtTextureQueryFailedDetail        = 46;
    public const int EvtFrameConsumerThrewDetail        = 47;
    public const int EvtDuplicationRecreateAttemptFailedDetail = 48;
    public const int EvtSamplerProcessFailedDetail      = 49;
    public const int EvtFrameOwnershipRecoveryAbandoned = 50;
    public const int EvtDuplicationRecreateAbandoned    = 51;
    public const int EvtCaptureLoopCrashed              = 52;
    public const int EvtCaptureLoopEnded                = 53;
    public const int EvtAcquireFrameIncident            = 54;
    public const int EvtAcquireFrameRecovered           = 55;
    public const int EvtCaptureLoopStopTimedOut         = 56;
    public const int EvtSubscriberThrew                 = 57;
    public const int EvtCaptureCleanupFailed            = 58;
    public const int EvtHdrDetectionFailed              = 59;
    public const int EvtMonitorNotFound                 = 60;
    public const int EvtCaptureAccessIncident           = 61;
    public const int EvtCaptureAccessRecovered          = 62;
    public const int EvtCaptureIncidentAbandoned        = 63;
    public const int EvtInterfaceCaptureStarted         = 64;
    public const int EvtInterfaceWindowCaptured         = 65;
    public const int EvtInterfaceWindowCaptureFailed    = 66;
    public const int EvtInterfaceCaptureCompleted       = 67;
    public const int EvtInterfaceCaptureStopped         = 68;
    public const int EvtSamplerPathSelected             = 69;
    public const int EvtSamplerPathFallback             = 70;

    [NonEvent]
    private bool IsAmbientDetailEnabled(Keywords keywords)
        => OperationalLogAdmission.IsScopedDetailEnabled(
            OperationalLogActivity.Ambient, this,
            EventLevel.Verbose, (EventKeywords)keywords);

    [Event(EvtScreenCaptureStarting,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Screen capture starting")]
    public void ScreenCaptureStarting()
    {
        if (IsEnabled()) WriteEvent(EvtScreenCaptureStarting);
    }

    [Event(EvtScreenCaptureStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Screen capture started")]
    public void ScreenCaptureStarted(string adapter, string feature_level, string monitor,
        int width, int height, string format, string hdr_state, int rate_hz)
    {
        if (IsEnabled())
            WriteEvent(EvtScreenCaptureStarted, adapter, feature_level, monitor,
                width, height, format, hdr_state, rate_hz);
    }

    [Event(EvtCaptureSessionConfigured,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "hmon=0x{0:X} | width={1}x{2} | format={3} | hdr_state={4} | peak_lum={5:F0} | timeout_ms={6} | throttle_ms={7}")]
    public void CaptureSessionConfigured(long hmon, int width, int height, string format, string hdr_state, double peak_lum, int timeout_ms, int throttle_ms)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Ambient, this,
                EventLevel.Verbose,
                (EventKeywords)(Keywords.Capture | Keywords.Lifecycle)))
            WriteEvent(EvtCaptureSessionConfigured, hmon, width, height, format, hdr_state, peak_lum, timeout_ms, throttle_ms);
    }

    [Event(EvtCaptureStartFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Screen capture failed to start\nstage={0} | hr=0x{1:X8} | ex_type={2} | ex_message={3}")]
    public void CaptureStartFailed(string stage, int hr, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureStartFailed, stage, hr, ex_type, ex_message);
    }

    [Event(EvtTargetMonitorResolved,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "device_name={0} | hmon=0x{1:X}")]
    public void TargetMonitorResolved(string device_name, long hmon)
    {
        if (IsEnabled()) WriteEvent(EvtTargetMonitorResolved, device_name, hmon);
    }

    [Event(EvtMonitorNotFound,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Selected monitor not found, capturing the primary monitor instead\nrequested={0}")]
    public void MonitorNotFound(string requested)
    {
        if (IsEnabled()) WriteEvent(EvtMonitorNotFound, requested);
    }

    [Event(EvtCaptureLoopWaitFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "The screen capture loop failed while stopping, and the stop went on\nex_type={0} | ex_message={1}")]
    public void CaptureLoopWaitFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureLoopWaitFailed, ex_type, ex_message);
    }

    [Event(EvtCaptureLoopStopTimedOut,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "Capture loop did not stop in time, releasing the device anyway\nelapsed_ms={0}")]
    public void CaptureLoopStopTimedOut(long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureLoopStopTimedOut, elapsed_ms);
    }

    [Event(EvtScreenCaptureStopped,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Screen capture stopped")]
    public void ScreenCaptureStopped(string reason, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtScreenCaptureStopped, reason, duration_ms);
    }

    [Event(EvtScreenCaptureStoppedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "frames={0} | duration_ms={1} | fps_avg={2:F1}")]
    public void ScreenCaptureStoppedDetail(long frames, long duration_ms, double fps_avg)
    {
        if (IsEnabled()) WriteEvent(EvtScreenCaptureStoppedDetail, frames, duration_ms, fps_avg);
    }

    [Event(EvtCaptureCleanupFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "A screen capture resource could not be released and may stay held\nstep={0} | ex_type={1} | ex_message={2}")]
    public void CaptureCleanupFailed(string step, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureCleanupFailed, step, ex_type, ex_message);
    }

    [Event(EvtCaptureLoopEnded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "capture loop ended")]
    public void CaptureLoopEnded(string outcome, string reason, long frames, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureLoopEnded, outcome, reason, frames, elapsed_ms);
    }

    [Event(EvtCaptureLoopCrashed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Screen capture loop crashed and is stopping\nhr=0x{0:X8} | ex_type={1} | ex_message={2}")]
    public void CaptureLoopCrashed(int hr, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureLoopCrashed, hr, ex_type, ex_message);
    }

    [Event(EvtDeviceLost,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Graphics device lost, screen capture is stopping\nhr=0x{0:X8}")]
    public void DeviceLost(int hr)
    {
        if (IsEnabled()) WriteEvent(EvtDeviceLost, hr);
    }

    [Event(EvtFrameOwnershipRecoveryAbandoned,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Screen capture is stuck on an unreleased frame and is stopping\nattempts={0} | max_attempts={1} | hr=0x{2:X8}")]
    public void FrameOwnershipRecoveryAbandoned(int attempts, int max_attempts, int hr)
    {
        if (IsEnabled()) WriteEvent(EvtFrameOwnershipRecoveryAbandoned, attempts, max_attempts, hr);
    }

    [Event(EvtAccessLostRecovering,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Screen capture lost the desktop and is being recreated")]
    public void AccessLostRecovering()
    {
        if (IsAmbientDetailEnabled(Keywords.Capture)) WriteEvent(EvtAccessLostRecovering);
    }

    [Event(EvtAcquireFrameFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "hr=0x{0:X8} | backoff_ms={1}")]
    public void AcquireFrameFailed(int hr, int backoff_ms)
    {
        if (IsAmbientDetailEnabled(Keywords.Capture)) WriteEvent(EvtAcquireFrameFailed, hr, backoff_ms);
    }

    [Event(EvtAcquireFrameIncident,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Screen capture cannot read frames and keeps retrying\nhr=0x{0:X8} | failures={1}")]
    public void AcquireFrameIncident(int hr, int failures)
    {
        if (IsEnabled()) WriteEvent(EvtAcquireFrameIncident, hr, failures);
    }

    [Event(EvtAcquireFrameRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "Screen capture reads frames again")]
    public void AcquireFrameRecovered(long failures, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtAcquireFrameRecovered, failures, duration_ms);
    }

    [Event(EvtCaptureAccessIncident,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Screen capture keeps losing the display and reopening it\ncause={0} | losses={1} | window_ms={2}")]
    public void CaptureAccessIncident(string cause, int losses, long window_ms)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureAccessIncident, cause, losses, window_ms);
    }

    [Event(EvtCaptureAccessRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "Screen capture holds the display again")]
    public void CaptureAccessRecovered(long losses, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureAccessRecovered, losses, duration_ms);
    }

    [Event(EvtCaptureIncidentAbandoned,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Screen capture stopped with an incident still open")]
    public void CaptureIncidentAbandoned(string incident, int count, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureIncidentAbandoned, incident, count, duration_ms);
    }

    [Event(EvtTextureQueryFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "ex_type={0} | ex_message={1}")]
    public void TextureQueryFailedDetail(string ex_type, string ex_message)
    {
        if (IsAmbientDetailEnabled(Keywords.Capture))
            WriteEvent(EvtTextureQueryFailedDetail, ex_type, ex_message);
    }

    [Event(EvtFrameConsumerThrewDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "ex_type={0} | ex_message={1}")]
    public void FrameConsumerThrewDetail(string ex_type, string ex_message)
    {
        if (IsAmbientDetailEnabled(Keywords.Capture))
            WriteEvent(EvtFrameConsumerThrewDetail, ex_type, ex_message);
    }

    [Event(EvtSubscriberThrew,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "A screen capture event handler failed\nhandler={0} | ex_type={1} | ex_message={2}")]
    public void SubscriberThrew(string handler, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSubscriberThrew, handler, ex_type, ex_message);
    }

    [Event(EvtReleaseFrameNonZero,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "hr=0x{0:X8}")]
    public void ReleaseFrameNonZero(int hr)
    {
        if (IsAmbientDetailEnabled(Keywords.Capture)) WriteEvent(EvtReleaseFrameNonZero, hr);
    }

    [Event(EvtSecureDesktopRecovering,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "hr=0x{0:X8}")]
    public void SecureDesktopRecovering(int hr)
    {
        if (IsAmbientDetailEnabled(Keywords.Capture)) WriteEvent(EvtSecureDesktopRecovering, hr);
    }

    [Event(EvtDuplicationResizeDetected,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "old_width={0}x{1} | new_width={2}x{3}")]
    public void DuplicationResizeDetected(int old_width, int old_height, int new_width, int new_height)
    {
        if (IsAmbientDetailEnabled(Keywords.Capture))
            WriteEvent(EvtDuplicationResizeDetected, old_width, old_height, new_width, new_height);
    }

    [Event(EvtDuplicationRecreated,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "attempt={0} | width={1}x{2}")]
    public void DuplicationRecreated(int attempt, int width, int height)
    {
        if (IsAmbientDetailEnabled(Keywords.Capture))
            WriteEvent(EvtDuplicationRecreated, attempt, width, height);
    }

    [Event(EvtDuplicationRecreateAttemptFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Reopening the capture stream failed and will be retried\nattempt={0} | hr=0x{1:X8} | ex_type={2} | ex_message={3}")]
    public void DuplicationRecreateAttemptFailed(int attempt, int hr, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtDuplicationRecreateAttemptFailed, attempt, hr, ex_type, ex_message);
    }

    [Event(EvtDuplicationRecreateAttemptFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "attempt={0} | ex_type={1} | ex_message={2}")]
    public void DuplicationRecreateAttemptFailedDetail(int attempt, string ex_type, string ex_message)
    {
        if (IsAmbientDetailEnabled(Keywords.Capture))
            WriteEvent(EvtDuplicationRecreateAttemptFailedDetail, attempt, ex_type, ex_message);
    }

    [Event(EvtDuplicationRecreateRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "Screen capture recovered")]
    public void DuplicationRecreateRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtDuplicationRecreateRecovered);
    }

    [Event(EvtDuplicationRecreateEpisodeDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "outcome={0} | failures={1} | duration_ms={2}")]
    public void DuplicationRecreateEpisodeDetail(string outcome, int failures, long duration_ms)
    {
        if (!OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Ambient, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture)) return;
        WriteEvent(EvtDuplicationRecreateEpisodeDetail, outcome, failures, duration_ms);
    }

    [Event(EvtDuplicationRecreateAbandoned,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Screen capture could not be reopened and is stopping\nattempts={0} | hr=0x{1:X8} | ex_type={2} | ex_message={3}")]
    public void DuplicationRecreateAbandoned(int attempts, int hr, string ex_type, string ex_message)
    {
        if (IsEnabled())
            WriteEvent(EvtDuplicationRecreateAbandoned, attempts, hr, ex_type, ex_message);
    }

    [Event(EvtCaptureFormatRenegotiated,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "Capture surface renegotiated after a display change")]
    public void CaptureFormatRenegotiated()
    {
        if (IsEnabled()) WriteEvent(EvtCaptureFormatRenegotiated);
    }

    [Event(EvtCaptureFormatRenegotiatedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "old_format={0} | new_format={1} | hdr_state={2} | peak_lum={3:F0} | width={4}x{5} | attempt={6}")]
    public void CaptureFormatRenegotiatedDetail(string old_format, string new_format, string hdr_state, double peak_lum, int width, int height, int attempt)
    {
        if (IsAmbientDetailEnabled(Keywords.Capture | Keywords.Lifecycle))
            WriteEvent(EvtCaptureFormatRenegotiatedDetail, old_format, new_format, hdr_state, peak_lum, width, height, attempt);
    }

    [Event(EvtHdrDetectionFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "HDR detection failed, capture assumes SDR\nhr=0x{0:X8} | ex_type={1} | ex_message={2}")]
    public void HdrDetectionFailed(int hr, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtHdrDetectionFailed, hr, ex_type, ex_message);
    }

    [Event(EvtSamplerInitialized,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)(Keywords.Pipeline | Keywords.Lifecycle),
           Message = "cols={0}x{1} | target_mip={2} | tone_map={3} | peak_lum={4:F0}")]
    public void SamplerInitialized(int cols, int rows, int target_mip, string tone_map, double peak_lum)
    {
        if (IsEnabled()) WriteEvent(EvtSamplerInitialized, cols, rows, target_mip, tone_map, peak_lum);
    }

    [Event(EvtSamplerPathSelected,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Pipeline | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Frame sampler path selected")]
    public void SamplerPathSelected(string path, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtSamplerPathSelected, path, reason);
    }

    [Event(EvtSamplerPathFallback,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)(Keywords.Pipeline | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Frame sampler fell back to the legacy path\nasked={0} | obtained={1} | hr=0x{2:X8} | reason={3}")]
    public void SamplerPathFallback(string asked, string obtained, int hr, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtSamplerPathFallback, asked, obtained, hr, reason);
    }

    [Event(EvtSamplerMapFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "hr=0x{0:X8}")]
    public void SamplerMapFailedDetail(int hr)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Ambient, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtSamplerMapFailedDetail, hr);
    }

    [Event(EvtSamplerProcessFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "ex_type={0} | ex_message={1}")]
    public void SamplerProcessFailedDetail(string ex_type, string ex_message)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Ambient, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtSamplerProcessFailedDetail, ex_type, ex_message);
    }

    [Event(EvtHeartbeat,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Message = "period_ms={0} | frames_acquired={1} | frames_dropped={2} | p50_acquire_us={3} | p95_acquire_us={4} | p50_sample_us={5} | p95_sample_us={6}")]
    public void Heartbeat(int period_ms, int frames_acquired, int frames_dropped,
        long p50_acquire_us, long p95_acquire_us,
        long p50_sample_us, long p95_sample_us)
    {
        if (!OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Ambient, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Heartbeat)) return;
        WriteEvent(EvtHeartbeat, period_ms, frames_acquired, frames_dropped,
            p50_acquire_us, p95_acquire_us, p50_sample_us, p95_sample_us);
    }
}
