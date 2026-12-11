using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Audio.Views;

public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "GeneralMicrophoneCard",
            Keywords = ["mic", "source", "recording"],
        },

        new SettingSearchEntry
        {
            LabelKey = "RecordingMicrophonePropertiesCard",
            Keywords = ["gain", "volume", "level", "windows", "clipping", "saturation", "input"],
        },

        new SettingSearchEntry
        {
            LabelKey = "RecordingExclusiveModeCard",
            Keywords = ["exclusive", "wasapi", "raw", "direct", "latency", "lock"],
        },

        new SettingSearchEntry
        {
            LabelKey = "RecordingVoiceLevelCard",
            Keywords = ["threshold", "dbfs", "speech", "sensitivity", "noise", "segmenter", "meter", "listen"],
        },

        new SettingSearchEntry
        {
            LabelKey = "RecordingPagePreprocessingCard",
            Keywords = ["dsp", "noise", "gain", "boost"],
        },

        new SettingSearchEntry
        {
            LabelKey = "RecordingPageMicCheckCard",
            Keywords = ["test", "meter", "calibrate", "volume"],
        },

        new SettingSearchEntry
        {
            LabelKey = "RecordingPageListeningTestCard",
            Keywords = ["listen", "playback", "hear", "speakers", "headphones"],
        },

    ];
}
