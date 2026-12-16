using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Diagnostics;
using System.Globalization;

namespace Deckle.Audio.Views;

// ViewModel for RecordingPage — bridges CaptureSettings to the XAML via
// x:Bind.
//
// Pattern: Load() pulls from the POCOs, property changes push back via
// PushToSettings(). The _isSyncing flag prevents re-saving during Load().
public partial class RecordingViewModel : ObservableObject
{
    private bool _isSyncing;

    // ── Microphone ──────────────────────────────────────────────────────────

    // The MMDevice endpoint id of the chosen microphone; empty is the system
    // default, followed as Windows changes it.
    [ObservableProperty]
    public partial string AudioInputEndpointId { get; set; } = "";

    partial void OnAudioInputEndpointIdChanged(string value)
    {
        if (_isSyncing) return;
        // The id names a device, not a person: an endpoint id is a GUID Windows
        // assigns, safe to log.
        DeckleSettingsUxSource.Log.SettingChanged("Audio input device", value.Length == 0 ? "system default" : value);
        PushToSettings();
    }

    // Hold the microphone alone while dictating (CaptureSettings.ExclusiveMode).
    [ObservableProperty]
    public partial bool ExclusiveMode { get; set; }

    partial void OnExclusiveModeChanged(bool value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    // ── Voice level ─────────────────────────────────────────────────────────
    //
    // dBFS, the POCO's unit: the level above which Deckle hears voice, read by
    // the low-audio warning and the HUD outline. A cleared
    // number field gives NaN, which is not pushed.

    [ObservableProperty]
    public partial double VoiceLevelDbfs { get; set; }

    partial void OnVoiceLevelDbfsChanged(double value)
    {
        if (_isSyncing || double.IsNaN(value)) return;
        PushToSettings();
    }

    // The maximum recording length is not set here: it sits on Dictation >
    // General (TranscriptionViewModel), which writes CaptureSettings.
    // MaxRecordingDurationSeconds itself. This view model must not write it
    // back: PushToSettings below leaves it as it finds it.

    // ── Transcription pre-processing (DSP black box) ──────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPlaybackChoice))]
    public partial bool PreprocessingEnabled { get; set; }

    partial void OnPreprocessingEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        // On = active. The DSP self-adjusts on every recording (a no-op when
        // the mic is already at target); the microphone test's verdict only
        // advises whether turning it on is worth it.
        PushToSettings();
    }

    // ── Microphone test verdict ───────────────────────────────────────────────
    //
    // Four mutually-exclusive advice flags drive four InfoBars (IsOpen is a
    // plain bool, so no value converter is needed); MicResultDetail carries the
    // raw → normalised dBFS line, and the margin to the voice level, shown
    // alongside the verdict.

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMicCheckNote))]
    public partial bool AdviceRecommended { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMicCheckNote))]
    public partial bool AdviceMarginal { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMicCheckNote))]
    public partial bool AdviceNotNeeded { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMicCheckNote))]
    public partial bool AdviceError { get; set; }

    // Whether the test has a note to show: its verdict, or a failed playback.
    // The page shows the row that holds the InfoBars only then, so a closed
    // row leaves no empty padding.
    public bool HasMicCheckNote =>
        AdviceRecommended || AdviceMarginal || AdviceNotNeeded || AdviceError || PlaybackFailed;

    [ObservableProperty]
    public partial string MicResultDetail { get; set; } = "";

    private void ClearMicResult()
    {
        AdviceRecommended = false;
        AdviceMarginal    = false;
        AdviceNotNeeded   = false;
        AdviceError       = false;
        MicResultDetail   = "";
    }

    // The microphone-level capture lives on the Diagnostics page, under
    // Detailed logs.

    // ── Sync with CaptureSettingsService ────────────────────────────────────

    public RecordingViewModel()
    {
        _isSyncing = true;

        // Seed from the POCO initializers, not hand-copied literals — the same
        // single source the composer's reset defaults read. The device has no
        // composed default (runtime hardware enumeration); the POCO's empty id,
        // the system default, is its default.
        AudioInputEndpointId = new CaptureSettings().AudioInputEndpointId;
        ExclusiveMode = new CaptureSettings().ExclusiveMode;
        VoiceLevelDbfs = new CaptureSettings().VoiceLevelDbfs;
        PreprocessingEnabled = new PreprocessingSettings().Enabled;

        // _isSyncing stays true — Load() will set it to false.
    }

    public void Load()
    {
        _isSyncing = true;
        try
        {
            var capture = CaptureSettingsService.Instance.Current;

            AudioInputEndpointId = capture.AudioInputEndpointId;
            ExclusiveMode = capture.ExclusiveMode;
            VoiceLevelDbfs = capture.VoiceLevelDbfs;
            PreprocessingEnabled = capture.Preprocessing.Enabled;
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void PushToSettings()
    {
        var capture = CaptureSettingsService.Instance.Current;

        capture.AudioInputEndpointId = AudioInputEndpointId;
        capture.ExclusiveMode = ExclusiveMode;
        if (!double.IsNaN(VoiceLevelDbfs)) capture.VoiceLevelDbfs = VoiceLevelDbfs;
        capture.Preprocessing.Enabled = PreprocessingEnabled;

        CaptureSettingsService.Instance.Save();
    }
}
