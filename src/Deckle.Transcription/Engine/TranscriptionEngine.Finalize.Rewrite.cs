using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.Localization;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    private RewriteJob? PlanRewrite(
        DictationRecord dictation, RewriteStepPlan plan, DictationBatchRewriter? rewriter)
    {
        string rawText = dictation.RawText;
        string delivered = dictation.Delivered;

        if (plan.Forced is { } forced)
            return new RewriteJob(dictation, forced, copy => RewriteWhole(rawText, delivered, forced, copy));

        if (plan.MissingProfileAbove(rawText.Length) is { } missing)
        {
            DeckleWhispSource.Log.ManualProfileNotFound();
            DeckleWhispSource.Log.ManualProfileNotFoundDetail(missing);
        }

        if (plan.Highest(rawText.Length) is not { Profile: { } profile } top)
            return null;

        if (rewriter is not null)
        {
            int blockChars = top.BlockChars;
            return new RewriteJob(
                dictation, profile, copy => ApplyPassageRewrite(delivered, rewriter, profile, blockChars, copy));
        }

        return new RewriteJob(dictation, profile, copy => RewriteWhole(rawText, delivered, profile, copy));
    }

    private FinalizeRewrite RewriteWhole(
        string rawText, string delivered, RewriteProfile profile, Func<string, bool> copy)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var result = _rewrite.Rewrite(rawText, profile);
        stopwatch.Stop();

        string finalText = delivered;
        if (string.IsNullOrWhiteSpace(result.Text))
        {
            DeckleWhispSource.Log.RewriteFellBackToRaw("empty_result", stopwatch.ElapsedMilliseconds);
        }
        else if (copy(result.Text))
        {
            finalText = result.Text;
        }
        else
        {
            DeckleWhispSource.Log.RewriteFellBackToRaw("copy_failed", stopwatch.ElapsedMilliseconds);
        }

        return new FinalizeRewrite(
            finalText,
            profile,
            stopwatch.ElapsedMilliseconds,
            result.LoadMs,
            result.PromptEvalMs,
            result.EvalMs,
            result.PromptTokens,
            result.EvalTokens,
            result.CacheWriteTokens,
            result.CacheReadTokens,
            StopWaitPaths.Whole,
            Waited: 1,
            Queued: 0,
            Resent: 0,
            WaitLoadMs: result.LoadMs,
            TailChars: rawText.Length);
    }

    private readonly record struct FinalizeRewrite(
        string Text,
        RewriteProfile? Profile,
        long LlmMs,
        long LlmLoadMs,
        long LlmPromptEvalMs,
        long LlmEvalMs,
        int LlmPromptTokens,
        int LlmEvalTokens,
        int LlmCacheWriteTokens = 0,
        int LlmCacheReadTokens = 0,
        string WaitPath = StopWaitPaths.None,
        int Waited = 0,
        int Queued = 0,
        int Resent = 0,
        long WaitLoadMs = 0,
        int TailChars = 0)
    {
        public static FinalizeRewrite Verbatim(string text) =>
            new(text, null, 0, 0, 0, 0, 0, 0);
    }
}
