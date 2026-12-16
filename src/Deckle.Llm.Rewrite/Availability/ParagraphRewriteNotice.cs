namespace Deckle.Llm.Rewrite;

public static class ParagraphRewriteNotices
{
    public static bool NeedsSetup(ParagraphRewriteAvailability availability) => availability switch
    {
        ParagraphRewriteAvailability.OllamaUnreachable => true,
        ParagraphRewriteAvailability.ModelMissing      => true,
        ParagraphRewriteAvailability.ProviderOff       => true,
        _                                              => false,
    };
}
