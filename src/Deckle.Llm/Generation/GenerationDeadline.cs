namespace Deckle.Llm;

// The longest wait any caller grants a generation. Generous enough for slow
// CPU-only local setups on long transcripts, but still guards against a stuck
// worker. Lives beside the seam because the Ollama busy-poll log line quotes
// it next to the elapsed wait, and the rewrite service arms its timeout with
// it.
public static class GenerationDeadline
{
    // The longest reply the current Claude models allow (128,000 tokens) takes
    // close to 55 minutes at a slow 40 tokens a second, so a shorter deadline
    // would cut a long rewrite in its turn.
    public static readonly TimeSpan HardCap = TimeSpan.FromMinutes(60);
}
