using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    // ── Streaming pipeline ──────────────────────────────────────────────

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
           Message = "utterances={0,3} | audio_s={1,6:F1} | whisper_ms={2,6} | words={3,5} | n_seg={4,3}")]
    public void StreamingDrainedDetail(int n_utterances, double audio_s, long whisper_ms, int words, int n_seg)
    {
        // The take's utterance totals: a summary record.
        if (OperationalLogAdmission.IsSummaryEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtStreamingDrainedDetail, n_utterances, audio_s, whisper_ms, words, n_seg);
    }

    // ── Utterance failures: one incident per take ───────────────────────
    //
    // The first failed utterance of a take opens the incident with its cause;
    // later ones stay Verbose; the next utterance that transcribes closes it.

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

    // Utterances the segmenter cut but the consumer never transcribed.
    // reason (closed vocabulary): prime_failed.
    [Event(EvtUtterancesDiscarded,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Some speech was discarded without transcription, so its text is missing\nreason={0} | discarded={1}")]
    public void UtterancesDiscarded(string reason, int discarded)
    {
        if (IsEnabled()) WriteEvent(EvtUtterancesDiscarded, reason, discarded);
    }

    // An utterance the model decoded but whose result no speaker could have
    // produced from that audio, left out of the text. Milestone: it is work
    // declared as not done, with the numbers that justified it.
    // reason (closed vocabulary): token_rate, low_confidence.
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

    // The level of the audio handed to the backend, after preprocessing and the
    // VAD trim, so it reads against the pre-processing input level. audio_ms and
    // the levels describe the utterance alone; pad_ms is the noise tail appended
    // after it, so the backend receives audio_ms + pad_ms.
    [Event(EvtUtteranceSentToBackend,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "index={0,3} | audio_ms={1,6} | rms_dbfs={2,6:F1} | peak_dbfs={3,6:F1} | pad_ms={4,4}")]
    public void UtteranceSentToBackend(int index, int audio_ms, double rms_dbfs, double peak_dbfs, int pad_ms)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtUtteranceSentToBackend, index, audio_ms, rms_dbfs, peak_dbfs, pad_ms);
    }

    // hangover_used_ms is the silence the segmenter waited before closing the
    // utterance, 0 when the end of capture closed it. Frames are 50 ms.
    [Event(EvtSegmenterUtteranceEmitted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "index={0,3} | voiced_frames={1,5} | kept_frames={2,5} | start_s={3,7:F2} | end_s={4,7:F2} | hangover_used_ms={5,5}")]
    public void SegmenterUtteranceEmitted(int index, int voiced_frames, int kept_frames, double start_s, double end_s, int hangover_used_ms)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtSegmenterUtteranceEmitted, index, voiced_frames, kept_frames, start_s, end_s, hangover_used_ms);
    }

    // Once per second during streaming capture, instead of one event per frame:
    // the take's heartbeat, so the Summary verbosity admits it. rms_dbfs is the
    // energy mean of the second and rms_max_dbfs its loudest 50 ms frame; state
    // is the segmenter's at the tick. A table row (DictationTableTemplateTests).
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

    // Logs the effective segmenter parameters at the start of each segmented
    // session, so a log is reproducible whether the values come from the
    // defaults or a settings.json override (a value out of its range is logged
    // clamped, as the segmenter uses it). Version 2: version 1 carried the
    // voice level, the hangover ramp and its curve.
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

    // The voice detection model is not ready, so the session is not cut: the
    // whole take reaches the backend as one utterance at its end. Once per
    // session; the cause is the Deckle-Vad incident (SpeechTrimUnavailable).
    [Event(EvtSegmenterUncut,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "A take is not cut into utterances because voice detection is not ready")]
    public void SegmenterUncut()
    {
        if (IsEnabled()) WriteEvent(EvtSegmenterUncut);
    }

    // Voice detection threw during a take: the rest of the take is not cut and
    // reaches the backend as one utterance at its end.
    [Event(EvtSegmenterJudgeFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Voice detection failed during a take, so the rest of it is not cut\nex_type={0} | ex_message={1}")]
    public void SegmenterJudgeFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtSegmenterJudgeFailed, ex_type, ex_message);
    }

    // A voiced span shorter than the fixed minimum speech
    // (SpeechSegmenter.MinSpeechMs), discarded as a noise blip.
    [Event(EvtSegmenterBlipDropped,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "voiced_frames={0,3} | voiced_ms={1,4}")]
    public void SegmenterBlipDropped(int voiced_frames, int voiced_ms)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtSegmenterBlipDropped, voiced_frames, voiced_ms);
    }

    // backlog_after is the channel depth right after this utterance was
    // dequeued; near 0 means the consumer has caught up with the producer.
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
