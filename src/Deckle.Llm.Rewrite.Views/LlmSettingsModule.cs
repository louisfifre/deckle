using Deckle.Catalog;

namespace Deckle.Llm.Rewrite.Views;

public static class LlmSettingsModule
{
    public const string PageTag = "Deckle.Llm.Rewrite.Views.LlmPage, Deckle.Llm.Rewrite.Views";

    public static Func<bool>? TranscriptionStreams { get; set; }

    public static Func<bool>? ParagraphCorrectionOn { get; set; }

    public static TypedTextRewriteSetting? TypedTextRewrite { get; set; }

    public static PhotoDescriptionModelSetting? PhotoDescriptionModel { get; set; }

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = "llm",
        PageTag = PageTag,
        OwningAssembly = "Deckle.Llm.Rewrite.Views",
        Glyph = Glyphs.Sparkle,
        Order = order,
    };
}
