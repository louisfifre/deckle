using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Audio.Views;

public partial class RecordingViewModel
{
    public IReadOnlyList<SettingDescriptor> VoiceLevelSettings =>
    [
        Setting.Magnitude("RecordingVoiceLevelCard",
            () => VoiceLevelDbfs,
            value => VoiceLevelDbfs = value,
            new MagnitudeArgs(-90, 0, Unit: "dBFS", Slider: false),
            defaultValue: () => new CaptureSettings().VoiceLevelDbfs),
    ];

    public IReadOnlyList<SettingDescriptor> ExclusiveModeSettings =>
    [
        Setting.Toggle("RecordingExclusiveModeCard",
            () => ExclusiveMode,
            value => ExclusiveMode = value,
            defaultValue: () => new CaptureSettings().ExclusiveMode),
    ];

    public IReadOnlyList<SettingDescriptor> PreprocessingSettings =>
    [
        Setting.Group("RecordingPagePreprocessingCard",
            () => PreprocessingEnabled,
            value => PreprocessingEnabled = value,
            [],
            defaultValue: () => new PreprocessingSettings().Enabled),
    ];
}
