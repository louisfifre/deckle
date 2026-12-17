using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Audio;

[EventSource(Name = "Deckle-Audio")]
public sealed class DeckleAudioSource : DeckleEventSource
{
    public static readonly DeckleAudioSource Log = new();

    private DeckleAudioSource() { }

    public const int EvtLowAudioDetected          = 4;
    public const int EvtCaptureLagDetected        = 5;
    public const int EvtDurationCapReached        = 6;
    public const int EvtCaptureCompleted          = 9;
    public const int EvtRecordingTooShortToMeasure  = 10;
    public const int EvtSettingsLoaded            = 13;
    public const int EvtSettingsLoadComplete      = 14;
    public const int EvtSettingsLoadWarning       = 15;
    public const int EvtSettingsLoadError         = 16;
    public const int EvtLowAudioDetectedDetail    = 19;
    public const int EvtCaptureLagDetectedDetail  = 20;
    public const int EvtDurationCapReachedDetail  = 21;
    public const int EvtRecordingTailSummaryDetail = 23;
    public const int EvtAudioFileDecoded           = 26;
    public const int EvtAudioFileDecodedDetail     = 27;
    public const int EvtCaptureLagRecovered        = 32;
    public const int EvtRecordingStarted           = 34;
    public const int EvtCaptureStarted             = 35;
    public const int EvtMicrophoneOpenFailed       = 36;
    public const int EvtRecordingCompleted         = 38;
    public const int EvtRecordingFailed            = 39;
    public const int EvtNoAudioDataDetected        = 40;
    public const int EvtAudioDataRecovered         = 41;
    public const int EvtPlaybackStarted            = 43;
    public const int EvtPlaybackCompleted          = 44;
    public const int EvtPlaybackFailed             = 45;
    public const int EvtPlaybackStalled            = 46;
    public const int EvtPlaybackSkipped            = 47;
    public const int EvtAudioFileDecodeStarted     = 48;
    public const int EvtAudioFileDecodeFailed      = 49;
    public const int EvtAudioFileDecodeFailedDetail = 50;
    public const int EvtAudioFileDecodeCrashed     = 51;
    public const int EvtCaptureSettingsResolved    = 52;
    public const int EvtCaptureReleaseFailed       = 53;
    public const int EvtCaptureReleaseRecovered    = 54;
    public const int EvtCaptureReleaseDetail       = 55;
    public const int EvtCaptureDrainDetail         = 56;
    public const int EvtRecordingAnomaliesSummary  = 57;
    public const int EvtCaptureModeFallback        = 58;
    public const int EvtMicrophoneDeviceLost       = 59;
    public const int EvtMicrophonePropertiesLaunchFailed = 60;

    [Event(EvtRecordingStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Version = 2,
           Message = "Recording started")]
    public void RecordingStarted(string purpose, string device_name, string endpoint_id, bool default_device, string capture_mode, bool exclusive, int sample_rate, int channels, string work_id)
    {
        if (IsEnabled())
            WriteEvent(EvtRecordingStarted, purpose, device_name, endpoint_id, default_device, capture_mode, exclusive, sample_rate, channels, work_id);
    }

    [Event(EvtCaptureStarted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Version = 2,
           Message = "requested_endpoint_id={0} | input_latency_ms={1:F1} | exclusive={2} | max_recording_s={3}")]
    public void CaptureStarted(string requested_endpoint_id, double input_latency_ms, bool exclusive, int max_recording_s)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtCaptureStarted, requested_endpoint_id, input_latency_ms, exclusive, max_recording_s);
    }

    [Event(EvtRecordingCompleted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "Recording complete")]
    public void RecordingCompleted(string purpose, string end_reason, double duration_s, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtRecordingCompleted, purpose, end_reason, duration_s, work_id);
    }

    [Event(EvtRecordingFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "The recording stopped on an error\nex_type={1} | ex_message={2} | purpose={0} | elapsed_ms={3} | work_id={4}")]
    public void RecordingFailed(string purpose, string ex_type, string ex_message, long elapsed_ms, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtRecordingFailed, purpose, ex_type, ex_message, elapsed_ms, work_id);
    }

    [Event(EvtCaptureCompleted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Summary,
           Message = "audio_s={0,6:F1} | buffers={1,5} | bytes={2,9} | rms_avg={3:F4} | rms_peak={4:F4} | dbfs_avg={5,6:F1}")]
    public void CaptureCompleted(double audio_s, int buffers, int bytes, double rms_avg, double rms_peak, double dbfs_avg)
    {
        if (OperationalLogAdmission.IsScopedSummaryEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtCaptureCompleted, audio_s, buffers, bytes, rms_avg, rms_peak, dbfs_avg);
    }

    [Event(EvtCaptureDrainDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Version = 2,
           Message = "drain_ms={0,5} | tail_ms={1,4} | tail_reads={2,2}")]
    public void CaptureDrainDetail(long drain_ms, long tail_ms, long tail_reads)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtCaptureDrainDetail, drain_ms, tail_ms, tail_reads);
    }

    [Event(EvtRecordingTailSummaryDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "tail_ms={0,4} | tail_dbfs={1,6:F1} | tail_state={2}")]
    public void RecordingTailSummaryDetail(int tail_ms, double tail_dbfs, string tail_state)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtRecordingTailSummaryDetail, tail_ms, tail_dbfs, tail_state);
    }

    [Event(EvtMicrophoneOpenFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Version = 2,
           Message = "The microphone could not be opened, so nothing is recorded\nstage={1} | error_code={2} | error_name={3} | device_name={5} | endpoint_id={4} | purpose={0}")]
    public void MicrophoneOpenFailed(string purpose, string stage, string error_code, string error_name, string endpoint_id, string device_name)
    {
        if (IsEnabled()) WriteEvent(EvtMicrophoneOpenFailed, purpose, stage, error_code, error_name, endpoint_id, device_name);
    }

    [Event(EvtMicrophoneDeviceLost,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "The microphone was lost during the recording, so it ends here\nerror_code={1} | error_name={2} | elapsed_ms={5} | device_name={4} | endpoint_id={3} | purpose={0}")]
    public void MicrophoneDeviceLost(string purpose, string error_code, string error_name, string endpoint_id, string device_name, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtMicrophoneDeviceLost, purpose, error_code, error_name, endpoint_id, device_name, elapsed_ms);
    }

    [Event(EvtCaptureModeFallback,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "The microphone was opened in a less direct mode than asked for\nreason={1} | error_code={2} | error_name={3} | device_name={5} | endpoint_id={4} | purpose={0}")]
    public void CaptureModeFallback(string purpose, string reason, string error_code, string error_name, string endpoint_id, string device_name)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureModeFallback, purpose, reason, error_code, error_name, endpoint_id, device_name);
    }

    [Event(EvtMicrophonePropertiesLaunchFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "The Windows microphone properties did not open\ntarget={0}")]
    public void MicrophonePropertiesLaunchFailed(string target)
    {
        if (IsEnabled()) WriteEvent(EvtMicrophonePropertiesLaunchFailed, target);
    }

    [Event(EvtCaptureReleaseFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Version = 2,
           Message = "The microphone was not released cleanly, so the next recording may fail to open it\nstage={0} | error_code={1} | error_name={2}")]
    public void CaptureReleaseFailed(string stage, string error_code, string error_name)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureReleaseFailed, stage, error_code, error_name);
    }

    [Event(EvtCaptureReleaseRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "The microphone is released cleanly again")]
    public void CaptureReleaseRecovered(int failures)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureReleaseRecovered, failures);
    }

    [Event(EvtCaptureReleaseDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Version = 2,
           Message = "stage={0} | error_code={1} | failures={2}")]
    public void CaptureReleaseDetail(string stage, string error_code, int failures)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtCaptureReleaseDetail, stage, error_code, failures);
    }

    // A muted or privacy-blocked microphone still delivers frames of silence: the low-audio warning catches it, not this event.
    [Event(EvtNoAudioDataDetected,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Version = 2,
           Message = "The microphone delivers no audio, so the recording is silent\nreason={0} | waited_ms={1} | device_name={3} | endpoint_id={2}")]
    public void NoAudioDataDetected(string reason, long waited_ms, string endpoint_id, string device_name)
    {
        if (IsEnabled()) WriteEvent(EvtNoAudioDataDetected, reason, waited_ms, endpoint_id, device_name);
    }

    [Event(EvtAudioDataRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "The microphone delivers audio again")]
    public void AudioDataRecovered(long waited_ms)
    {
        if (IsEnabled()) WriteEvent(EvtAudioDataRecovered, waited_ms);
    }

    [Event(EvtLowAudioDetected,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Nothing rose above the voice level at the start of the recording, so the microphone may be muted or the voice level set too high")]
    public void LowAudioDetected()
    {
        if (IsEnabled()) WriteEvent(EvtLowAudioDetected);
    }

    [Event(EvtLowAudioDetectedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "recording_ms={0} | min_sustained_ms={1} | voice_level_dbfs={2}")]
    public void LowAudioDetectedDetail(int recording_ms, int min_sustained_ms, double voice_level_dbfs)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtLowAudioDetectedDetail, recording_ms, min_sustained_ms, voice_level_dbfs);
    }

    [Event(EvtCaptureLagDetected,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Capture,
           Version = 2,
           Message = "The capture loop fell behind the microphone\nbehind_ms={0}")]
    public void CaptureLagDetected(int behind_ms)
    {
        if (IsEnabled()) WriteEvent(EvtCaptureLagDetected, behind_ms);
    }

    [Event(EvtCaptureLagDetectedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Version = 2,
           Message = "behind_ms={0} | iter={1} | wait_ms={2} | prev_iter_ms={3} | gc0={4} | gc1={5} | gc2={6}")]
    public void CaptureLagDetectedDetail(int behind_ms, long iter, long wait_ms, long prev_iter_ms, int gc0, int gc1, int gc2)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtCaptureLagDetectedDetail, behind_ms, iter, wait_ms, prev_iter_ms, gc0, gc1, gc2);
    }

    [Event(EvtCaptureLagRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Message = "The capture loop recovered")]
    public void CaptureLagRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtCaptureLagRecovered);
    }

    [Event(EvtRecordingAnomaliesSummary,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Tags = ObservationTags.Milestone,
           Version = 2,
           Message = "Recording anomalies")]
    public void RecordingAnomaliesSummary(
        int no_data_stalls, long no_data_longest_gap_ms, bool no_data_recovered,
        int lag_occurrences, bool lag_recovered, int lag_max_behind_ms,
        int recording_ms, string work_id)
    {
        if (IsEnabled())
            WriteEvent(EvtRecordingAnomaliesSummary,
                no_data_stalls, no_data_longest_gap_ms, no_data_recovered,
                lag_occurrences, lag_recovered, lag_max_behind_ms,
                recording_ms, work_id);
    }

    [Event(EvtDurationCapReached,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "Recording stopped at the maximum duration, so later speech was not recorded")]
    public void DurationCapReached()
    {
        if (IsEnabled()) WriteEvent(EvtDurationCapReached);
    }

    [Event(EvtDurationCapReachedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "audio_s={0:F1} | cap_s={1}")]
    public void DurationCapReachedDetail(double audio_s, int cap_s)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)(Keywords.Capture | Keywords.Lifecycle)))
            WriteEvent(EvtDurationCapReachedDetail, audio_s, cap_s);
    }

    [Event(EvtPlaybackStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "Playback started")]
    public void PlaybackStarted(string device_name, int device_id, int sample_rate, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtPlaybackStarted, device_name, device_id, sample_rate, duration_ms);
    }

    [Event(EvtPlaybackCompleted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "Playback ended")]
    public void PlaybackCompleted(string outcome, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtPlaybackCompleted, outcome, elapsed_ms);
    }

    [Event(EvtPlaybackFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Push | Keywords.Lifecycle),
           Message = "Audio could not play on the speaker\nstage={0} | mmsys_err={1} | mmsys_name={2} | win32_error={3} | device_name={4} | sample_rate={5}")]
    public void PlaybackFailed(string stage, uint mmsys_err, string mmsys_name, int win32_error, string device_name, int sample_rate)
    {
        if (IsEnabled())
            WriteEvent(EvtPlaybackFailed, stage, mmsys_err, mmsys_name, win32_error, device_name, sample_rate);
    }

    [Event(EvtPlaybackStalled,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "The speaker did not finish the clip\nreason={0} | waited_ms={1} | duration_ms={2}")]
    public void PlaybackStalled(string reason, long waited_ms, long duration_ms)
    {
        if (IsEnabled()) WriteEvent(EvtPlaybackStalled, reason, waited_ms, duration_ms);
    }

    [Event(EvtPlaybackSkipped,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "Audio playback was skipped, so nothing was heard\nreason={0}")]
    public void PlaybackSkipped(string reason)
    {
        if (IsEnabled()) WriteEvent(EvtPlaybackSkipped, reason);
    }

    [Event(EvtAudioFileDecodeStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Decoding an audio file")]
    public void AudioFileDecodeStarted(string extension)
    {
        if (IsEnabled()) WriteEvent(EvtAudioFileDecodeStarted, extension);
    }

    [Event(EvtAudioFileDecoded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "Decoded an audio file for transcription")]
    public void AudioFileDecoded()
    {
        if (IsEnabled()) WriteEvent(EvtAudioFileDecoded);
    }

    [Event(EvtAudioFileDecodedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Capture,
           Message = "source={0} | duration_s={1:F1} | decoded_samples={2} | elapsed_ms={3}")]
    public void AudioFileDecodedDetail(string source, double duration_s, int decoded_samples, long elapsed_ms)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Capture))
            WriteEvent(EvtAudioFileDecodedDetail, source, duration_s, decoded_samples, elapsed_ms);
    }

    [Event(EvtAudioFileDecodeFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "An audio file could not be decoded, so its audio is unavailable\nreason={0} | hr=0x{1:X8} | elapsed_ms={2}")]
    public void AudioFileDecodeFailed(string reason, int hr, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtAudioFileDecodeFailed, reason, hr, elapsed_ms);
    }

    [Event(EvtAudioFileDecodeFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "source={0}")]
    public void AudioFileDecodeFailedDetail(string source)
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)(Keywords.Capture | Keywords.Lifecycle)))
            WriteEvent(EvtAudioFileDecodeFailedDetail, source);
    }

    [Event(EvtAudioFileDecodeCrashed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)(Keywords.Capture | Keywords.Lifecycle),
           Message = "Decoding an audio file stopped on an error, so its audio is unavailable\nex_type={0} | ex_message={1} | elapsed_ms={2}")]
    public void AudioFileDecodeCrashed(string ex_type, string ex_message, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtAudioFileDecodeCrashed, ex_type, ex_message, elapsed_ms);
    }

    [Event(EvtRecordingTooShortToMeasure,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Message = "The recording was too short to measure microphone levels")]
    public void RecordingTooShortToMeasure()
    {
        if (OperationalLogAdmission.IsScopedDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Heartbeat))
            WriteEvent(EvtRecordingTooShortToMeasure);
    }

    [Event(EvtSettingsLoaded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The audio settings were loaded")]
    public void SettingsLoaded(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoaded, message);
    }

    [Event(EvtSettingsLoadComplete,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "message={0}")]
    public void SettingsLoadComplete(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadComplete, PathRedaction.Redact(message));
    }

    [Event(EvtSettingsLoadWarning,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The audio settings store worked around a problem\nmessage={0}")]
    public void SettingsLoadWarning(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadWarning, message);
    }

    [Event(EvtSettingsLoadError,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The audio settings could not be saved or applied\nmessage={0}")]
    public void SettingsLoadError(string message)
    {
        if (IsEnabled()) WriteEvent(EvtSettingsLoadError, message);
    }

    [Event(EvtCaptureSettingsResolved,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Version = 2,
           Message = "endpoint_id={0} | max_recording_s={1} | preprocessing={2} | voice_level_dbfs={3}")]
    public void CaptureSettingsResolved(string endpoint_id, int max_recording_s, bool preprocessing, double voice_level_dbfs)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtCaptureSettingsResolved, endpoint_id, max_recording_s, preprocessing, voice_level_dbfs);
    }
}
