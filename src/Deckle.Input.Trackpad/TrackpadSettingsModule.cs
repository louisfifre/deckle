using Deckle.Catalog;

namespace Deckle.Input.Trackpad;

public static class TrackpadSettingsModule
{
    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = "trackpad",
        PageTag = "Deckle.Input.Trackpad.TrackpadPage, Deckle.Input.Trackpad",
        OwningAssembly = "Deckle.Input.Trackpad",
        Glyph = Glyphs.Trackpad,
        Order = order,
    };
}
