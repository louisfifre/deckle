namespace Deckle.Llm;

public readonly record struct GenerationResult(
    string? Text,
    long    TotalMs,
    long    LoadMs,
    long    PromptEvalMs,
    long    EvalMs,
    int     PromptTokens,
    int     EvalTokens,
    int     CacheWriteTokens = 0,
    int     CacheReadTokens = 0,
    bool    StoppedForLength = false);
