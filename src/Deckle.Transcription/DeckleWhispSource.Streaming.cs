using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    [Event(EvtStreamingDrained,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Streaming complete")]
    public void StreamingDrained()
    {
        if (IsEnabled()) WriteEvent(EvtStreamingDrained);
    }

    [Event(EvtStreamingDrainedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Summary,
           Message = "n_utterances={0,3} | audio_s={1,6:F1} | whisper_ms={2,6} | words={3,5} | n_seg={4,3}")]
    public void StreamingDrainedDetail(int n_utterances, double audio_s, long whisper_ms, int words, int n_seg)
    {
        if (OperationalLogAdmission.IsSummaryEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtStreamingDrainedDetail, n_utterances, audio_s, whisper_ms, words, n_seg);
    }

    [Event(EvtUtteranceSkipped,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "An utterance could not be transcribed, and dictation went on without it\nindex={0} | ex_type={1} | ex_message={2}")]
    public void UtteranceSkipped(int index, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtUtteranceSkipped, index, ex_type, ex_message);
    }

    [Event(EvtUtteranceSkippedRepeat,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "index={0,3} | ex_type={1} | ex_message={2}")]
    public void UtteranceSkippedRepeat(int index, string ex_type, string ex_message)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtUtteranceSkippedRepeat, index, ex_type, ex_message);
    }

    [Event(EvtUtterancesRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Utterances transcribe again")]
    public void UtterancesRecovered(int skipped)
    {
        if (IsEnabled()) WriteEvent(EvtUtterancesRecovered, skipped);
    }

    [Event(EvtUtterancesDiscarded,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Some speech was discarded without transcription, so its text is missing\nreason={0} | discarded={1}")]
    public void UtterancesDiscarded(string reason, int discarded)
    {
        if (IsEnabled()) WriteEvent(EvtUtterancesDiscarded, reason, discarded);
    }

    [Event(EvtUtterancePhantomRejected,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Utterance rejected as a phantom")]
    public void UtterancePhantomRejected(
        int index, string reason, int audio_ms, int text_tokens,
        double tokens_per_s, double avg_p, double min_p)
    {
        if (IsEnabled())
            WriteEvent(EvtUtterancePhantomRejected, index, reason, audio_ms, text_tokens, tokens_per_s, avg_p, min_p);
    }

    [Event(EvtUtteranceSentToBackend,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "index={0,3} | audio_ms={1,6} | rms_dbfs={2,6:F1} | peak_dbfs={3,6:F1} | pad_ms={4,4}")]
    public void UtteranceSentToBackend(int index, int audio_ms, double rms_dbfs, double peak_dbfs, int pad_ms)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtUtteranceSentToBackend, index, audio_ms, rms_dbfs, peak_dbfs, pad_ms);
    }

    [Event(EvtSegmenterUtteranceEmitted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "index={0,3} | voiced_frames={1,5} | kept_frames={2,5} | start_s={3,7:F2} | end_s={4,7:F2} | hangover_used_ms={5,5}")]
    public void SegmenterUtteranceEmitted(int index, int voiced_frames, int kept_frames, double start_s, double end_s, int hangover_used_ms)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtSegmenterUtteranceEmitted, index, voiced_frames, kept_frames, start_s, end_s, hangover_used_ms);
    }

    [Event(EvtStreamingHeartbeat,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Tags = ObservationTags.Summary,
           Message = "state={0,-8} | rms_dbfs={1,6:F1} | rms_max_dbfs={2,6:F1} | utterance_ms={3,6} | hangover_required_ms={4,5} | backlog={5,3} | emitted={6,3} | recording_s={7,5}")]
    public void StreamingHeartbeat(string state, double rms_dbfs, double rms_max_dbfs, int utterance_ms, int hangover_required_ms, int backlog, int emitted, int recording_s)
    {
        if (OperationalLogAdmission.IsSummaryEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Heartbeat))
            WriteEvent(EvtStreamingHeartbeat, state, rms_dbfs, rms_max_dbfs, utterance_ms, hangover_required_ms, backlog, emitted, recording_s);
    }

    [Event(EvtStreamingPipelineStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Streaming pipeline started")]
    public void StreamingPipelineStarted()
    {
        if (IsEnabled()) WriteEvent(EvtStreamingPipelineStarted);
    }

    [Event(EvtSegmenterSettingsSnapshot,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Version = 2,
           Message = "cut_silence_ms={0} | paragraph_pause_ms={1} | margin_ms={2} | min_speech_ms={3} | threshold={4:F2}")]
    public void SegmenterSettingsSnapshot(
        int cut_silence_ms,
        int paragraph_pause_ms,
        int margin_ms,
        int min_speech_ms,
        double threshold)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(
                EvtSegmenterSettingsSnapshot,
                cut_silence_ms,
                paragraph_pause_ms,
                margin_ms,
                min_speech_ms,
                threshold);
    }

    [Event(EvtSegmenterUncut,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "A take is not cut into utterances because voice detection is not ready")]
    public void SegmenterUncut()
    {
        if (IsEnabled()) WriteEvent(EvtSegmenterUncut);
    }

    [Event(EvtSegmenterJudgeFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Voice detection failed during a take, so the rest of it is not cut\nex_type={0} | ex_message={1}")]
    public void SegmenterJudgeFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSegmenterJudgeFailed, ex_type, ex_message);
    }

    [Event(EvtSegmenterBlipDropped,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "voiced_frames={0,3} | voiced_ms={1,4}")]
    public void SegmenterBlipDropped(int voiced_frames, int voiced_ms)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtSegmenterBlipDropped, voiced_frames, voiced_ms);
    }

    [Event(EvtConsumerUtterance,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "index={0,3} | whisper_ms={1,6} | words={2,4} | segments={3,3} | backlog_after={4,3} | aborted={5}")]
    public void ConsumerUtterance(int index, long whisper_ms, int words, int segments, int backlog_after, bool aborted)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtConsumerUtterance, index, whisper_ms, words, segments, backlog_after, aborted);
    }
}
