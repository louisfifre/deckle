using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Diagnostics.Logging.Views;

public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "LoggingDetailedCard",
            Keywords = ["verbosity", "verbose", "debug", "details", "summary", "troubleshoot"],
        },
        new SettingSearchEntry
        {
            LabelKey = "LoggingAmbientCard",
            Keywords = ["lighting", "capture", "hue"],
        },
        new SettingSearchEntry
        {
            LabelKey = "LoggingTranscriptionCard",
            Keywords = ["transcription", "speech", "file"],
        },
        new SettingSearchEntry
        {
            LabelKey = "LoggingLlmCard",
            Keywords = ["llm", "tokens", "usage", "cost", "ollama", "claude", "openai", "rewrite"],
        },
        new SettingSearchEntry
        {
            LabelKey = "LoggingAutocorrectCard",
            Keywords = ["typing", "correction", "learning"],
        },
        new SettingSearchEntry
        {
            LabelKey = "LoggingInputCard",
            Keywords = ["raw input", "trackpad", "gesture", "input"],
        },
        new SettingSearchEntry
        {
            LabelKey = "LoggingWindowingCard",
            Keywords = ["windowing", "monitor", "display", "placement", "dpi"],
        },

        new SettingSearchEntry
        {
            LabelKey = "GeneralAppLogCard",
            Keywords = ["trace", "application log", "debug", "troubleshoot", "retention", "archive", "disk", "history"],
        },

        new SettingSearchEntry
        {
            LabelKey = "GeneralStorageFolderCard",
            Keywords = ["directory", "location", "path", "telemetry", "corpus", "wav"],
        },
        new SettingSearchEntry
        {
            LabelKey = "DiagnosticsFilesCard",
            Keywords = ["crash", "troubleshoot", "debug", "logs"],
        },
    ];
}
