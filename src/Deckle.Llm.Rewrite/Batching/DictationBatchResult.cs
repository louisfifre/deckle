namespace Deckle.Llm.Rewrite;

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
