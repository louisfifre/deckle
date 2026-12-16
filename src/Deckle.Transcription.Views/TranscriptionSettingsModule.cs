using Deckle.Catalog;

namespace Deckle.Transcription.Views;

public static class TranscriptionSettingsModule
{
    public const string ResourceLibrary = "Deckle.Transcription.Views";

    public const string PageTag = "Deckle.Transcription.Views.TranscriptionPage, Deckle.Transcription.Views";

    public const string ModuleId = "whisp";

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = ModuleId,
        PageTag = PageTag,
        OwningAssembly = ResourceLibrary,
        Glyph = Glyphs.Speech,
        Order = order,
    };
}
