using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Audio.Views;

// ── RecordingViewModel — settings manifest ────────────────────────────────────
//
// The declarative half of RecordingPage, kept beside the ViewModel that owns the
// values rather than in the page code-behind. Each entry declares one setting —
// its kind, its localization key, its glyph, and typed selectors onto this VM's
// own properties — and SettingsComposer turns the list into SettingsCards.
//
// The microphone ComboBox (runtime PortAudio enumeration, the page's untitled top
// card) and the microphone test's verdict InfoBars (readouts, not values) stay
// hand-authored in the page — neither fits the flat get/set descriptor model.
public partial class RecordingViewModel
{
    // Voice level — a number field in dBFS, no slider: the value is read
    // against a microphone, not dragged by feel. The default reads the POCO
    // initializer, like every other default here.
    public IReadOnlyList<SettingDescriptor> VoiceLevelSettings =>
    [
        Setting.Magnitude("RecordingVoiceLevelCard",
            () => VoiceLevelDbfs,
            value => VoiceLevelDbfs = value,
            new MagnitudeArgs(-90, 0, Unit: "dBFS", Slider: false),
            defaultValue: () => new CaptureSettings().VoiceLevelDbfs),
    ];

    // Exclusive access to the microphone, off by default (it locks every other
    // application out of the microphone while a dictation runs). The default
    // reads the POCO initializer.
    public IReadOnlyList<SettingDescriptor> ExclusiveModeSettings =>
    [
        Setting.Toggle("RecordingExclusiveModeCard",
            () => ExclusiveMode,
            value => ExclusiveMode = value,
            defaultValue: () => new CaptureSettings().ExclusiveMode),
    ];

    // Transcription pre-processing (the DSP black box), a single opt-in toggle.
    // The default selector reads the POCO initializer (new PreprocessingSettings().Enabled),
    // so the resettable default and the persisted default are the one same literal —
    // the card's reset goes active exactly when the toggle leaves that value.
    public IReadOnlyList<SettingDescriptor> PreprocessingSettings =>
    [
        Setting.Toggle("RecordingPagePreprocessingCard",
            () => PreprocessingEnabled,
            value => PreprocessingEnabled = value,
            defaultValue: () => new PreprocessingSettings().Enabled),
    ];

    // The microphone-level capture lives on the Diagnostics page, under
    // Detailed logs.
}
