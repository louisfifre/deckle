using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.Localization;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    internal sealed record StreamingRewrite(RewriteStepPlan Plan, DictationBatchRewriter? Rewriter);

    private StreamingRewriteTake StartStreamingRewrite()
    {
        LlmSettings llm = _host.Llm;
        RewriteStepPlan plan = RewriteProfileSelection.ForTake(llm, TakeProfileId, streamingTranscription: true);
        if (!plan.RewritesWhileSpeaking) return new StreamingRewriteTake(plan, null);

        return new StreamingRewriteTake(plan, new DictationBatchRewriter(_rewrite, plan.FirstBlockChars));
    }

    private sealed class StreamingRewriteTake(RewriteStepPlan plan, DictationBatchRewriter? rewriter)
    {
        int _rawChars;
        bool _pendingParagraphBreak;

        public RewriteStepPlan Plan => plan;
        public DictationBatchRewriter? Rewriter => rewriter;

        public string? Snapshot() => rewriter?.Snapshot();

        public void OnUtterance(string text, bool endedOnSilence)
        {
            if (rewriter is null) return;

            if (_rawChars > 0) _rawChars += _pendingParagraphBreak ? 2 : 1;
            _rawChars += text.Length;
            _pendingParagraphBreak = endedOnSilence;

            if (plan.Highest(_rawChars) is { Profile: { } profile } step)
                rewriter.Use(profile, step.BlockChars);
            rewriter.Push(text, endedOnSilence);
        }
    }

    private IDisposable? FeedStreamingRewrite(StreamingRewriteTake take)
    {
        if (take.Rewriter is not { } rewriter) return null;

        Action onReturned = () => RaiseTranscriptChanged(rewriter.Snapshot(), TranscriptChangeKind.Revised);
        rewriter.BatchReturned += onReturned;

        Action<TranscribedUtterance> handler = u => take.OnUtterance(u.Text, u.EndedOnSilence);
        UtteranceTranscribed += handler;
        return new UtteranceSubscription(this, handler, () => rewriter.BatchReturned -= onReturned);
    }

    private FinalizeRewrite ApplyPassageRewrite(
        string delivered, DictationBatchRewriter rewriter, RewriteProfile profile, int blockChars)
    {
        RaiseStatus(StatusPhase.Rewriting, Loc.Format("Status_Rewriting_Format", profile.Name));

        rewriter.Use(profile, blockChars);
        DictationBatchResult result = rewriter.Assemble();

        string finalText = delivered;
        if (result.FallbackCount < result.BatchCount
            && !string.IsNullOrWhiteSpace(result.Text)
            && result.Text != delivered)
        {
            if (CopyToClipboard(result.Text)) finalText = result.Text;
        }

        return new FinalizeRewrite(
            finalText,
            profile,
            result.LlmMs,
            result.LlmLoadMs,
            result.LlmPromptEvalMs,
            result.LlmEvalMs,
            result.LlmPromptTokens,
            result.LlmEvalTokens,
            result.LlmCacheWriteTokens,
            result.LlmCacheReadTokens,
            result.ResentRequests > 0 ? StopWaitPaths.StepChange : StopWaitPaths.LastBlock,
            result.WaitedRequests,
            result.QueuedRequests,
            result.ResentRequests,
            result.WaitLoadMs,
            result.TailChars);
    }

    private sealed class UtteranceSubscription(
        TranscriptionEngine engine,
        Action<TranscribedUtterance> handler,
        Action? onDispose = null) : IDisposable
    {
        public void Dispose()
        {
            engine.UtteranceTranscribed -= handler;
            onDispose?.Invoke();
        }
    }
}
