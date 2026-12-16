using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Llm.Rewrite.Views;

// ── SettingsSearch — LlmPage's search contribution ────────────────────────────
//
// One SettingSearchEntry per findable card on the Rewriting page, flat and static
// so the shell's search index can pull it at boot without composing the page.
//
// The index resolves display text from the module's PRI subtree by LabelKey
// alone, so the keys are all it needs.
//
// Coverage is hybrid, because the page is:
//   • bespoke cards — their Tag is authored by hand in the section XAML.
//   • runtime lists (profiles, providers, models) — no per-item card to index;
//     each is one section-level entry with a LiteralLabel, targeting the Tag
//     on its section block.
//   • the dictation steps — one entry on "Rewrite dictations", the card
//     always shown, heading the panel of the steps; "Rewrite while I speak"
//     shows only in that panel, and the steps are a runtime list.
//   • "Rewrite typed text" — its card, shown only with the Autocorrect
//     module, as the Autocorrect page's own cards are.
//
// Maintenance contract: a card added to this page is a card added here. LabelKey
// must equal the card's Tag, the handle the post-navigation scroll-to looks for.
public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "LlmDictationEnableCard",
            Keywords = ["ai", "rephrase", "reword", "polish", "profile", "rewrite", "dictation", "step", "length", "characters",
                        "minutes", "streaming", "stop", "timeline", "speak", "live", "block",
                        "while I speak"],
        },
        new SettingSearchEntry
        {
            LabelKey = "LlmTypedTextEnableCard",
            Keywords = ["ai", "rewrite", "autocorrect", "paragraph", "shift+enter", "typed", "keyboard",
                        "correct", "ollama"],
        },

        new SettingSearchEntry
        {
            LabelKey = "LlmProfilesSection",
            LiteralLabel = "Profiles",
            Keywords = ["preset", "system prompt", "temperature", "persona"],
        },

        new SettingSearchEntry
        {
            LabelKey = "LlmProvidersSection",
            LiteralLabel = "Providers",
            Keywords = ["server", "host", "api", "address", "key", "claude", "lm studio", "ollama"],
        },

        new SettingSearchEntry
        {
            LabelKey = "LlmModelsSection",
            LiteralLabel = "Models",
            Keywords = ["ollama", "download", "install", "remove"],
        },
    ];
}
