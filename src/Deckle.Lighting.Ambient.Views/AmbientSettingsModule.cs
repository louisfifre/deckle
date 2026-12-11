using Deckle.Catalog;

namespace Deckle.Lighting.Ambient.Views;

public static class AmbientSettingsModule
{
    public const string ResourceLibrary = "Deckle.Lighting.Ambient.Views";

    public const string PageTag = "Deckle.Lighting.Ambient.Views.AmbientPage, Deckle.Lighting.Ambient.Views";

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = "ambient",
        PageTag = PageTag,
        OwningAssembly = ResourceLibrary,
        Glyph = Glyphs.Lightbulb,
        Order = order,
    };
}
