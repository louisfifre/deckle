namespace Deckle.Llm.Rewrite;

public enum ParagraphRewriteAvailability
{
    Unknown,

    Available,

    ProviderOff,

    OllamaUnreachable,

    ModelMissing,
}

public static class ParagraphRewriteAvailabilityNames
{
    public static string Name(this ParagraphRewriteAvailability availability) => availability switch
    {
        ParagraphRewriteAvailability.Available         => "available",
        ParagraphRewriteAvailability.ProviderOff       => "provider_off",
        ParagraphRewriteAvailability.OllamaUnreachable => "ollama_unreachable",
        ParagraphRewriteAvailability.ModelMissing      => "model_missing",
        _                                              => "unknown",
    };
}
