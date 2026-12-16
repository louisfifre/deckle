using Deckle.Catalog;

namespace Deckle.Diagnostics.Logging.Views;

public static class DiagnosticsSettingsModule
{
    public const string PageTag = "Deckle.Diagnostics.Logging.Views.DiagnosticsPage, Deckle.Diagnostics.Logging.Views";

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = "diagnostics",
        PageTag = PageTag,
        OwningAssembly = "Deckle.Diagnostics.Logging.Views",
        Glyph = Glyphs.Diagnostics,
        Order = order,
    };
}
