namespace Deckle.Llm.Rewrite;

// The assembled outcome of a batched rewrite: the text of the take, how many
// batches it took, how many kept their raw text, and the LLM figures summed
// over every batch for the take's telemetry. LlmMs is the sum of each
// Rewrite call's wall time; the batches run in parallel, so it measures the
// work done, not the wait the speaker saw. LlmPromptTokens is the input
// billed at the plain price; what the provider's prompt cache stored and read
// back over the take comes apart, as in GenerationResult.
//
// The "at stop" figures (the last five) describe the wait, taken in Assemble
// right after Complete flushed the open block: the requests still out then
// (WaitedRequests), those of them not yet sent (QueuedRequests) or sent again
// by a step taking over (ResentRequests), the raw characters the flush left to
// rewrite (TailChars) and the model load inside the waited requests
// (WaitLoadMs). LlmMs stays the sum over the take.
public sealed record DictationBatchResult(
    string Text,
    int    BatchCount,
    int    FallbackCount,
    long   LlmMs,
    long   LlmLoadMs,
    long   LlmPromptEvalMs,
    long   LlmEvalMs,
    int    LlmPromptTokens,
    int    LlmEvalTokens,
    int    LlmCacheWriteTokens = 0,
    int    LlmCacheReadTokens = 0,
    int    WaitedRequests = 0,
    int    QueuedRequests = 0,
    int    ResentRequests = 0,
    long   WaitLoadMs = 0,
    int    TailChars = 0);
