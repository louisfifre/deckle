using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Transcription.Views;

public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "TranscriptionStreamingEnabledCard",
            Keywords = ["transcription", "streaming", "realtime", "live", "segmenter", "utterance"],
        },

        new SettingSearchEntry
        {
            LabelKey = "GeneralOverlayExpander",
            Keywords = ["hud", "indicator", "fade", "position", "transcript", "panel"],
        },

        new SettingSearchEntry
        {
            LabelKey = "RecordingLimitCard",
            Keywords = ["recording", "duration", "length", "limit", "minutes", "cap", "stop", "cut off", "time"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TranscriptionSpeechEngineFold",
            Keywords = ["parakeet", "engine", "nvidia", "model", "folder",
                        "encoder", "precision", "fp16", "fp32"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TranscriptionUseGpuCard",
            Keywords = ["directml", "hardware"],
        },

        new SettingSearchEntry
        {
            LabelKey = "TranscriptionModelsDirCard",
            Keywords = ["directory", "path", "storage"],
        },
    ];

    public static IReadOnlyList<SettingSearchEntry> LexiconEntries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "LexiconAddCard",
            Keywords = ["vocabulary", "words", "names", "proper nouns", "dictionary",
                        "capital", "case", "hotwords"],
        },
        new SettingSearchEntry
        {
            LabelKey = "LexiconBoostCard",
            Keywords = ["boost", "bias", "favor"],
        },
    ];

    public static IReadOnlyList<SettingSearchEntry> TelemetryEntries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "GeneralCorpusExpander",
            Keywords = ["corpus", "dataset", "recording", "training", "audio", "dictation", "transcription"],
        },
    ];
}
