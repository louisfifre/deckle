using Deckle.Catalog;

namespace Deckle.Settings;

// ── LexiconSettingsModule ─────────────────────────────────────────────────────
//
// The Lexicon page's nav identity: a top-level node of the rail that no module
// owns, since its sections come from several. The composition root registers it
// when at least one module that contributes a section is present.
public static class LexiconSettingsModule
{
    public const string PageTag = "Deckle.Settings.LexiconPage, Deckle.Settings";

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = "lexicon",
        PageTag = PageTag,
        OwningAssembly = "Deckle.Settings",
        LabelKey = "SettingsModuleNavLabel_Lexicon",
        Glyph = Glyphs.Lexicon,
        Order = order,
    };
}
