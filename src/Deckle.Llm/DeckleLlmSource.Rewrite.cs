using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Llm;

public sealed partial class DeckleLlmSource
{
    // ── Rewrite ─────────────────────────────────────────────────────────
    //
    // caller is the kind of rewrite (transcript, paragraph, sentence),
    // provider the provider id the profile names, engine the protocol behind
    // it: a provider added in Settings carries a generated id that says
    // nothing on its own. Signatures with mixed parameter types pass an
    // explicit object[]: they match no typed WriteEvent overload, and an
    // explicit array keeps a near-match overload from ever being picked by
    // implicit conversion.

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

    // reason: no_provider (the profile names none), provider_missing (its id
    // is no longer in the list), provider_disabled, unresolved (anything
    // else the resolver refused).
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

    // The start and the end of one transcript rewrite: lasting work, so both
    // are in the log and share a work_id. A rewrite that fails or times out
    // ends with RewriteUnavailable or RewriteTimeout instead, which carry the
    // same work_id (and are Warnings, so the log keeps them anyway).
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

    // The three lines below belong to the interactive rewrites (paragraph,
    // sentence): detail, not log. They fire on every pause in typing and
    // none of them is lasting work worth a pair in the file.
    [Event(EvtRewriteStarted,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "caller={0} | provider={1} | engine={2} | model={3}")]
    public void RewriteStarted(string caller, string provider, string engine, string model)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteStarted, new object[] { caller, provider, engine, model });
    }

    // What the engine is about to send, emitted by the engine for any caller
    // of the generation seam.
    [Event(EvtGenerationStartedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "chars={0} | model={1} | profile={2} | family={3} | options={4}")]
    public void GenerationStartedDetail(int chars, string model, string profile, string family, string options)
    {
        if (IsEnabled()) WriteEvent(EvtGenerationStartedDetail, chars, model, profile, family, options);
    }

    // What the engine received back, emitted by the engine for any caller of
    // the generation seam (a rewrite closes its own milestone after it).
    // stop_reason is the provider's own word (stop, length, end_turn,
    // max_tokens), empty when it reports none: a
    // truncated answer shows here first. prompt_tokens is the input billed
    // at the plain price; a provider that caches prompts reports apart what
    // it stored this call (cache_write_tokens) and what it read back
    // (cache_read_tokens), and the whole prompt is the three together. A
    // batch that reads nothing while the one before it wrote is the sign of
    // a cache that does not serve.
    //
    // It is the one line per call that carries what the call cost, the
    // counts each provider's response already holds (Ollama's
    // prompt_eval_count and eval_count, the OpenAI-compatible usage, the
    // Messages API usage with its cache split), never a price. It is the LLM
    // activity's detail: off by default, admitted by Settings > Diagnostics >
    // Detailed logs > Language model calls. The template reads from the general to the
    // particular, so the fields a reader compares across calls line up: the
    // profile, the tokens, why it stopped, then the timings and the sizes.
    // The payload keeps its order.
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

    // An interactive rewrite whose caller withdrew it: a keystroke made the
    // paragraph stale.
    // Expected, so not a Warning, and Verbose like the Started it closes: a
    // cancellation is a normal end, and this one happens on every keystroke
    // that outruns a model.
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

    // The provider stopped the reply at its length cap: the text is kept, its
    // end is missing. Written whenever the source is enabled, like the timeout.
    [Event(EvtRewriteStoppedForLength,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The model stopped the rewrite at its length cap, so its end is missing\ncaller={0} | provider={1} | model={2} | out_chars={3} | work_id={4}")]
    public void RewriteStoppedForLength(string caller, string provider, string model, int out_chars, string work_id)
    {
        if (IsEnabled()) WriteEvent(EvtRewriteStoppedForLength, new object[] { caller, provider, model, out_chars, work_id });
    }

    // reason is the failure class RewriteFailureMessage.ReasonOf derives,
    // the same reading the overlay card words for the user. status is the
    // HTTP status when the server answered, 0 when it never did. work_id pairs
    // the line with the TranscriptRewriteStarted it ends; an interactive
    // rewrite has no such start and passes an empty string.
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

    // A raw interactive failure while its incident is already open: the
    // RewriteUnavailable that opened it is the visible line, the repeats
    // stay here so one unreachable server is one incident, not one Warning
    // per paragraph.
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

    // ── Paragraph offer ─────────────────────────────────────────────────
    //
    // One settled line per paragraph request, whatever became of it.
    // outcome: offered, cancelled, no_result, gate_rejected, identity,
    // stale, failed. Edit counts only, never the paragraph or its rewrite.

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
