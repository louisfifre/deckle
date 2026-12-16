using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Autocorrect.Views;

// ── SettingsSearch ────────────────────────────────────────────────────────────
//
// The module's contribution to the shell's cross-page search index: one
// SettingSearchEntry per findable card, in one list per page. The split is a hard
// requirement: the index stamps the page coordinates once per Register call, so
// cards pooled across pages would all navigate to the same one.
//
// The lists are spelled out as plain keys rather than derived from the page
// manifests, because those are instance properties of AutocorrectViewModel, whose
// construction loads the module's settings. One card added to a page is one entry
// added to that page's list.
public static class SettingsSearch
{
    // ── AutocorrectPage ──────────────────────────────────────────────────────
    //
    // A getter, not a list built once: the paragraph card exists only when the
    // App has said the Rewrite module is present
    // (AutocorrectSettingsModule.ParagraphCorrectionPresent), and the App sets
    // it before it registers.
    public static IReadOnlyList<SettingSearchEntry> Entries
    {
        get
        {
            var entries = new List<SettingSearchEntry>(PageEntries);
            if (AutocorrectSettingsModule.ParagraphCorrectionPresent)
                entries.Insert(1, ParagraphEntry);
            return entries;
        }
    }

    // The bespoke labels are supplied inline: the card is a hand-placed one
    // whose hit must read the same without the page ever being composed.
    private static readonly SettingSearchEntry ParagraphEntry = new()
    {
        LabelKey = "AutocorrectPage_ParagraphCard",
        LiteralLabel = "Correct a paragraph with Shift+Enter",
        Keywords = ["paragraph", "shift+enter", "ollama", "correction", "correct", "rewrite", "local"],
    };

    private static readonly SettingSearchEntry[] PageEntries =
    [
        new SettingSearchEntry
        {
            LabelKey = "AutocorrectPage_MasterCard",
            Keywords = ["spelling", "typo", "accents", "correction"],
        },

        new SettingSearchEntry
        {
            LabelKey = "AutocorrectPage_LexiconCard",
            LiteralLabel = "Lexicon",
            Keywords = ["lexicon", "words", "vocabulary", "excluded", "domains"],
        },
    ];

    // ── The sections lent to the Lexicon page ────────────────────────────────
    //
    // Registered under that page with this module's assembly. Their titles are
    // SettingsSection titles the index does not probe, so the labels are
    // supplied inline.
    public static IReadOnlyList<SettingSearchEntry> LexiconEntries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "AutocorrectPage_Section_Exclusions",
            LiteralLabel = "Excluded words",
            Keywords = ["exclude", "exception", "ignore", "never correct", "stop correcting", "word"],
        },

        new SettingSearchEntry
        {
            LabelKey = "LexicalDomainsPage_Section_Domains",
            LiteralLabel = "Lexical domains",
            Keywords =
            [
                "domain", "dictionary", "computing", "jargon", "terms", "lexicon",
                "vocabulary", "language",
            ],
        },
    ];

    // ── AppsEnrolledPage ─────────────────────────────────────────────────────
    public static IReadOnlyList<SettingSearchEntry> AppsEnrolledEntries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "AppsEnrolledPage_Section_Apps",
            LiteralLabel = "Apps",
            Keywords = ["application", "program", "per-app", "enrol", "enroll", "forget"],
        },
    ];
}
