using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Autocorrect.Views;

public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries
    {
        get
        {
            var entries = new List<SettingSearchEntry>(PageEntries);
            if (AutocorrectSettingsModule.ParagraphCorrectionPresent)
                entries.Insert(1, ParagraphEntry);
            if (AutocorrectSettingsModule.TranscriptionLexiconPresent)
                entries.Add(YourWordsEntry);
            return entries;
        }
    }

    private static readonly SettingSearchEntry ParagraphEntry = new()
    {
        LabelKey = "AutocorrectPage_ParagraphCard",
        LiteralLabel = "Correct a paragraph with Shift+Enter",
        Keywords = ["paragraph", "shift+enter", "ollama", "correction", "correct", "rewrite", "local"],
    };

    private static readonly SettingSearchEntry YourWordsEntry = new()
    {
        LabelKey = "AutocorrectPage_DeclaredWordsCard",
        LiteralLabel = "Lexicon",
        Keywords = ["lexicon", "dictation", "keep", "vocabulary", "declared"],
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
            LabelKey = "AutocorrectPage_Section_Exclusions",
            LiteralLabel = "Excluded words",
            Keywords = ["exclude", "exception", "ignore", "never correct", "stop correcting", "word"],
        },
    ];

    public static IReadOnlyList<SettingSearchEntry> LexicalDomainsEntries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "LexicalDomainsPage_Section_Domains",
            LiteralLabel = "Domains and languages",
            Keywords =
            [
                "domain", "dictionary", "computing", "jargon", "terms", "lexicon",
                "vocabulary", "language",
            ],
        },
    ];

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
