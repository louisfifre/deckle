using System;
using Deckle.Catalog;
using Deckle.Localization;

namespace Deckle.Autocorrect.Views;

// ── AutocorrectSettingsModule ─────────────────────────────────────────────────
//
// The autocorrect module's nav identity for the Settings shell: its pages, their
// icons and label keys. The composition root supplies only the Order.
//
// Two pages, one family: the Autocorrect page, plus Apps enrolled nested under
// it in the rail. The excluded words and the lexical domains are sections this
// module lends the Lexicon page (ExcludedWordsSection, LexicalDomainsSection).
public static class AutocorrectSettingsModule
{
    // This module's PRI subtree. Code resolving a module string through
    // Loc.GetFrom reads it from here, never from a repeated literal.
    public const string ResourceLibrary = "Deckle.Autocorrect.Views";

    public const string PageTag = "Deckle.Autocorrect.Views.AutocorrectPage, Deckle.Autocorrect.Views";

    public const string AppsEnrolledPageTag =
        "Deckle.Autocorrect.Views.AppsEnrolledPage, Deckle.Autocorrect.Views";

    private const string ModuleId = "autocorrect";

    // The Lexicon page of the Settings shell, where the "Lexicon" card leads. A
    // literal, as the page tag is the same Type.GetType string its rail entry
    // carries: this module does not reference the shell.
    public const string LexiconPageTag = "Deckle.Settings.LexiconPage, Deckle.Settings";

    // ── Paragraph correction ─────────────────────────────────────────────────
    //
    // The correction itself runs in the Rewrite module, which this one does not
    // reference; the App, which knows both, sets what the page needs. Unset (no
    // Rewrite module), the page has no Paragraph correction section.
    public static bool ParagraphCorrectionPresent { get; set; }

    // What paragraph correction lacks on this PC, so the bar says what to set
    // up. Read when the page shows and again after each
    // ParagraphCorrectionSetupChanged.
    public static Func<ParagraphCorrectionSetup>? ParagraphCorrectionSetup { get; set; }

    // The model the bar names, taken from the Rewrite module's pinned model.
    public static string ParagraphCorrectionModel { get; set; } = "";

    // Where "Open Rewriting" leads: the Rewriting page's tag.
    public static string? ParagraphCorrectionSetupPageTag { get; set; }

    // Raised by the App when the answer of ParagraphCorrectionNeedsSetup may
    // have changed. On any thread: the page marshals it.
    public static event Action? ParagraphCorrectionSetupChanged;

    public static void RaiseParagraphCorrectionSetupChanged() =>
        ParagraphCorrectionSetupChanged?.Invoke();

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = ModuleId,
        PageTag = PageTag,
        OwningAssembly = ResourceLibrary,
        Glyph = Glyphs.Autocorrect,
        Order = order,
    };

    // The child carries a Glyph like any module because the search index shows one
    // beside a hit; the rail deliberately renders it without (the parent's icon
    // names the family, indentation names the rest).
    public static SettingsModuleDescriptor DescribeAppsEnrolled(int order) => new()
    {
        Id = "autocorrect-apps",
        ParentId = ModuleId,
        PageTag = AppsEnrolledPageTag,
        OwningAssembly = ResourceLibrary,
        LabelKey = "SettingsModuleNavLabel_AppsEnrolled",
        Glyph = Glyphs.Autocorrect,
        Order = order,
    };
}
