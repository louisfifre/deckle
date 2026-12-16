using Deckle.Catalog;

namespace Deckle.App;

// ── LexiconSettingsPage ───────────────────────────────────────────────────────
//
// The Lexicon node of the settings rail and the sections it holds. The node sits
// at the root, right after Dictation, because the lexicon serves dictation and
// autocorrect alike, and it exists while either module is present. Each section
// registers only with the module that owns it: the person's words with
// transcription, the excluded words and the lexical domains with autocorrect.
// Kept apart from the startup wiring so a test registers exactly what the
// resident app registers, with no App instance.
internal static class LexiconSettingsPage
{
    internal const int Order = 150;

    internal const int WordsOrder = 100;
    internal const int ExcludedWordsOrder = 200;
    internal const int LexicalDomainsOrder = 300;

    internal static SettingsModuleDescriptor Describe() => Settings.LexiconSettingsModule.Describe(Order);

    // contribute is called once per module: its sections, the assembly whose
    // strings their search entries resolve from, and those entries. Once per
    // module because the search index keys a page's cards on the page and the
    // assembly, so a second call from the same assembly would replace the first.
    internal static void Register(
        bool transcriptionPresent,
        bool autocorrectPresent,
        Action<SettingsModuleDescriptor, IReadOnlyList<SettingSearchEntry>> registerPage,
        Action<IReadOnlyList<LexiconContribution>, string, IReadOnlyList<SettingSearchEntry>> contribute)
    {
        if (!transcriptionPresent && !autocorrectPresent) return;

        registerPage(Describe(), []);

        if (transcriptionPresent)
            contribute(
                [Transcription.Views.LexiconWordsSection.Contribution(WordsOrder)],
                Transcription.Views.TranscriptionSettingsModule.ResourceLibrary,
                Transcription.Views.SettingsSearch.LexiconEntries);

        if (autocorrectPresent)
            contribute(
                [
                    Autocorrect.Views.ExcludedWordsSection.Contribution(ExcludedWordsOrder),
                    Autocorrect.Views.LexicalDomainsSection.Contribution(LexicalDomainsOrder),
                ],
                Autocorrect.Views.AutocorrectSettingsModule.ResourceLibrary,
                Autocorrect.Views.SettingsSearch.LexiconEntries);
    }
}
