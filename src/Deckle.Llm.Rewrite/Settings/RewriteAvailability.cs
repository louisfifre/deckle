namespace Deckle.Llm.Rewrite;

public static class RewriteAvailability
{
    public static LlmSettings Settings(bool present, Func<LlmSettings> current) =>
        present
            ? current()
            : new LlmSettings { Profiles = [] };
}
