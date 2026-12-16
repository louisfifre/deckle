using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Llm.Rewrite.Views;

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
