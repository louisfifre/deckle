using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Llm;

public sealed partial class DeckleLlmSource
{
    [Event(EvtRewriteSkippedNoModel,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A rewrite was skipped because the profile has no model — set one in Settings → LLM")]
    public void RewriteSkippedNoModel()
    {
        if (IsEnabled()) WriteEvent(EvtRewriteSkippedNoModel);
    }

    [Event(EvtRewriteSkippedNoModelDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "profile={0}")]
    public void RewriteSkippedNoModelDetail(string profile)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteSkippedNoModelDetail, profile);
    }

    [Event(EvtRewriteSkippedNoProvider,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A rewrite was skipped because its provider is missing or disabled — check Settings → LLM\nreason={1} | caller={0}")]
    public void RewriteSkippedNoProvider(string caller, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteSkippedNoProvider, caller, reason);
    }

    [Event(EvtRewriteSkippedNoProviderDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "profile={0} | provider={1}")]
    public void RewriteSkippedNoProviderDetail(string profile, string provider)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteSkippedNoProviderDetail, profile, provider);
    }

    [Event(EvtTranscriptRewriteStarted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Rewriting the transcript")]
    public void TranscriptRewriteStarted(string provider, string engine, string model, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtTranscriptRewriteStarted, provider, engine, model, work_id);
    }

    [Event(EvtTranscriptRewriteCompleted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "Transcript rewrite complete")]
    public void TranscriptRewriteCompleted(string provider, long elapsed_ms, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtTranscriptRewriteCompleted, provider, elapsed_ms, work_id);
    }

    [Event(EvtRewriteStarted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "caller={0} | provider={1} | engine={2} | model={3}")]
    public void RewriteStarted(string caller, string provider, string engine, string model)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteStarted, new object[] { caller, provider, engine, model });
    }

    [Event(EvtGenerationStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "chars={0} | model={1} | profile={2} | family={3} | options={4}")]
    public void GenerationStartedDetail(int chars, string model, string profile, string family, string options)
    {
        if (IsEnabled()) WriteEvent(EvtGenerationStartedDetail, chars, model, profile, family, options);
    }

    [Event(EvtGenerationResponseDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "profile={3} | prompt_tokens={7} | eval_tokens={8} | cache_write_tokens={10} | cache_read_tokens={11} | stop_reason={9} | elapsed_ms={0} | load_ms={4} | prompt_eval_ms={5} | eval_ms={6} | in_chars={1} | out_chars={2}")]
    public void GenerationResponseDetail(
        long elapsed_ms, int in_chars, int out_chars, string profile,
        long load_ms, long prompt_eval_ms, long eval_ms,
        int prompt_tokens, int eval_tokens, string stop_reason,
        int cache_write_tokens = 0, int cache_read_tokens = 0)
    {
        if (OperationalLogAdmission.IsDetailEnabled(
                OperationalLogActivity.Llm, this, EventLevel.Verbose, (EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtGenerationResponseDetail, new object[]
            {
                elapsed_ms, in_chars, out_chars, profile,
                load_ms, prompt_eval_ms, eval_ms,
                prompt_tokens, eval_tokens, stop_reason,
                cache_write_tokens, cache_read_tokens,
            });
    }

    [Event(EvtRewriteCompleted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "caller={0} | provider={1} | elapsed_ms={2}")]
    public void RewriteCompleted(string caller, string provider, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteCompleted, new object[] { caller, provider, elapsed_ms });
    }

    [Event(EvtRewriteCancelled,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "caller={0} | provider={1} | elapsed_ms={2}")]
    public void RewriteCancelled(string caller, string provider, long elapsed_ms)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteCancelled, new object[] { caller, provider, elapsed_ms });
    }

    [Event(EvtRewriteTimeout,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A rewrite timed out, so the text was not rewritten\ncaller={0} | provider={1} | model={2} | elapsed_ms={3} | cap_s={4:F0} | work_id={5}")]
    public void RewriteTimeout(string caller, string provider, string model, long elapsed_ms, double cap_s, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteTimeout, new object[] { caller, provider, model, elapsed_ms, cap_s, work_id });
    }

    [Event(EvtRewriteStoppedForLength,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The model stopped the rewrite at its length cap, so its end is missing\ncaller={0} | provider={1} | model={2} | out_chars={3} | work_id={4}")]
    public void RewriteStoppedForLength(string caller, string provider, string model, int out_chars, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteStoppedForLength, new object[] { caller, provider, model, out_chars, work_id });
    }

    [Event(EvtRewriteUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A rewrite failed at its provider, so the text was not rewritten\nreason={3} | caller={0} | provider={1} | model={2} | status={4} | ex_type={5} | ex_message={6} | work_id={7}")]
    public void RewriteUnavailable(
        string caller, string provider, string model,
        string reason, int status, string ex_type, string ex_message, string work_id)
    {
        if (IsEnabled())
            WriteEvent(EvtRewriteUnavailable, new object[]
            {
                caller, provider, model, reason, status, ex_type, ex_message, work_id,
            });
    }

    [Event(EvtRewriteAttemptFailed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "reason={3} | caller={0} | provider={1} | model={2} | status={4} | ex_type={5} | ex_message={6} | failures={7}")]
    public void RewriteAttemptFailed(
        string caller, string provider, string model,
        string reason, int status, string ex_type, string ex_message, int failures)
    {
        if (IsEnabled())
            WriteEvent(EvtRewriteAttemptFailed, new object[]
            {
                caller, provider, model, reason, status, ex_type, ex_message, failures,
            });
    }

    [Event(EvtRewriteRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Tags = ObservationTags.Milestone,
           Message = "The rewriter answers again")]
    public void RewriteRecovered(string caller, string provider, int failures)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteRecovered, new object[] { caller, provider, failures });
    }

    [Event(EvtParagraphOfferSettled,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "outcome={0} | revision={1} | edits={2} | rejected_edits={3}")]
    public void ParagraphOfferSettled(string outcome, long revision, int edits, int rejected_edits)
    {
        if (IsEnabled()) WriteEvent(EvtParagraphOfferSettled, new object[] { outcome, revision, edits, rejected_edits });
    }

    [Event(EvtParagraphRewriteFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A paragraph rewrite offer could not be prepared, so none is shown\nex_type={0} | ex_message={1}")]
    public void ParagraphRewriteFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtParagraphRewriteFailed, ex_type, ex_message);
    }

}
