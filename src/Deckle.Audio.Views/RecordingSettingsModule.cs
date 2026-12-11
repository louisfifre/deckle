using Deckle.Catalog;

namespace Deckle.Audio.Views;

public static class RecordingSettingsModule
{
    internal const string DictationModuleId = "whisp";

    public const string PageTag = "Deckle.Audio.Views.RecordingPage, Deckle.Audio.Views";

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = "recording",
        ParentId = DictationModuleId,
        PageTag = PageTag,
        OwningAssembly = "Deckle.Audio.Views",
        Glyph = Glyphs.Microphone,
        Order = order,
    };
}
