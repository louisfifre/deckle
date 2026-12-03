using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    // ── Pipeline completion ─────────────────────────────────────────────

    [Event(EvtPipelineCompletedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "outcome={0}")]
    public void PipelineCompletedDetail(string outcome)
    {
        if (IsEnabled()) WriteEvent(EvtPipelineCompletedDetail, outcome);
    }


    [Event(EvtDictationCopied,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "Dictation completed and copied to the clipboard")]
    public void DictationCopied()
    {
        if (IsEnabled()) WriteEvent(EvtDictationCopied);
    }

    [Event(EvtFileTranscriptionCompleted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "File transcription completed and saved")]
    public void FileTranscriptionCompleted()
    {
        if (IsEnabled()) WriteEvent(EvtFileTranscriptionCompleted);
    }

    // The take's latency figures: a summary record, admitted from the Summary
    // verbosity, and a table row so that takes compare with each other.
    [Event(EvtPipelineTimings,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Summary,
           Message = "audio_s={0,6:F1} | model_load_ms={1,6} | hotkey_to_capture_ms={2,5} | record_drain_ms={3,5} | stop_to_pipeline_ms={4,6} | whisper_init_ms={5,6} | whisper_ms={6,6} | llm_ms={7,6} | clipboard_ms={8,5}")]
    public void PipelineTimings(double audio_s, long model_load_ms, long hotkey_to_capture_ms, long record_drain_ms, long stop_to_pipeline_ms, long whisper_init_ms, long whisper_ms, long llm_ms, long clipboard_ms)
    {
        if (!OperationalLogAdmission.IsSummaryEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(EvtPipelineTimings, audio_s, model_load_ms, hotkey_to_capture_ms, record_drain_ms, stop_to_pipeline_ms, whisper_init_ms, whisper_ms, llm_ms, clipboard_ms);
    }

    // The wait the person felt at Stop, and what it was made of: a summary
    // record, a table row so that takes compare. stop_to_text_ms: Stop press to
    // the first copy (transcription tail). stop_to_delivered_ms: Stop press to
    // the final text. rewrite_wait_ms: the rewrite's share at Stop. path
    // (StopWaitPaths): none, whole, last_block, step_change. waited: requests
    // still out at Stop; queued: of those, not yet sent; resent: of those, sent
    // again by a step taking over. load_ms: model load inside the wait.
    // tail_chars: raw characters the Stop had left to rewrite. start_chars: the
    // length at which rewriting starts in the person's settings.
    [Event(EvtStopWait, Level = EventLevel.Verbose, Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Summary,
           Message = "stop_to_text_ms={0,6} | stop_to_delivered_ms={1,6} | rewrite_wait_ms={2,6} | path={3,-11} | waited={4,3} | queued={5,3} | resent={6,3} | load_ms={7,6} | tail_chars={8,6} | start_chars={9,6}")]
    public void StopWait(long stop_to_text_ms, long stop_to_delivered_ms, long rewrite_wait_ms, string path, int waited, int queued, int resent, long load_ms, int tail_chars, int start_chars)
    {
        if (OperationalLogAdmission.IsSummaryEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtStopWait, stop_to_text_ms, stop_to_delivered_ms, rewrite_wait_ms, path, waited, queued, resent, load_ms, tail_chars, start_chars);
    }

    // The take keeps its raw transcript although a rewriting profile was
    // active. reason (closed vocabulary): empty_result (the rewriter returned
    // no text; its own provider logs why), copy_failed (the rewritten text
    // could not replace the raw copy on the clipboard, so the raw text is
    // what stays on the clipboard).
    [Event(EvtRewriteFellBackToRaw,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The rewrite was not applied, the raw transcript is delivered\nreason={0} | llm_ms={1}")]
    public void RewriteFellBackToRaw(string reason, long llm_ms)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteFellBackToRaw, reason, llm_ms);
    }

    // ── Corpus audio: one incident until a write succeeds ───────────────

    [Event(EvtCorpusAudioWriteFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The corpus audio could not be saved, corpus lines go without audio\nex_type={0} | ex_message={1}")]
    public void CorpusAudioWriteFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtCorpusAudioWriteFailed, ex_type, ex_message);
    }

    [Event(EvtCorpusAudioWriteRetryFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "ex_type={0} | ex_message={1}")]
    public void CorpusAudioWriteRetryFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtCorpusAudioWriteRetryFailed, ex_type, ex_message);
    }

    [Event(EvtCorpusAudioWriteRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Corpus audio is saved again")]
    public void CorpusAudioWriteRecovered(int failures)
    {
        if (IsEnabled()) WriteEvent(EvtCorpusAudioWriteRecovered, failures);
    }

    [Event(EvtPipelineLlmMetrics,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "ollama_load_ms={0,6} | prompt_eval_ms={1,6} | eval_ms={2,6} | prompt_tokens={3,6} | eval_tokens={4,6}")]
    public void PipelineLlmMetrics(long ollama_load_ms, long prompt_eval_ms, long eval_ms, int prompt_tokens, int eval_tokens)
    {
        if (OperationalLogAdmission.IsDetailEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtPipelineLlmMetrics, ollama_load_ms, prompt_eval_ms, eval_ms, prompt_tokens, eval_tokens);
    }

    // What the take delivered: a summary record. The profile is a name the
    // person chose, of any length, so it closes the row and moves no column.
    [Event(EvtPipelineOutputs,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Summary,
           Message = "n_seg={0,3} | chars={1,6} | words={2,5} | strategy={3,-7} | outcome={5,-13} | profile={4}")]
    public void PipelineOutputs(int n_seg, int chars, int words, string strategy, string profile, string outcome)
    {
        if (OperationalLogAdmission.IsSummaryEnabled(
                OperationalLogActivity.Transcription, this,
                EventLevel.Verbose, (EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtPipelineOutputs, n_seg, chars, words, strategy, profile, outcome);
    }
}
