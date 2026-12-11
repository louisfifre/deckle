using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Deckle.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using Deckle.Localization;

namespace Deckle.Audio.Views;

public partial class RecordingViewModel : ObservableObject
{
    private bool _isSyncing;

    [ObservableProperty]
    public partial string AudioInputEndpointId { get; set; } = "";

    partial void OnAudioInputEndpointIdChanged(string value)
    {
        if (_isSyncing) return;
        DeckleSettingsUxSource.Log.SettingChanged("Audio input device", value.Length == 0 ? "system default" : value);
        PushToSettings();
    }

    [ObservableProperty]
    public partial bool ExclusiveMode { get; set; }

    partial void OnExclusiveModeChanged(bool value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    [ObservableProperty]
    public partial double VoiceLevelDbfs { get; set; }

    partial void OnVoiceLevelDbfsChanged(double value)
    {
        if (_isSyncing || double.IsNaN(value)) return;
        PushToSettings();
    }

    [ObservableProperty]
    public partial bool PreprocessingEnabled { get; set; }

    partial void OnPreprocessingEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMicCheckNote))]
    public partial bool IsMeasuringMic { get; set; }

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

    public bool HasMicCheckNote =>
        IsMeasuringMic || AdviceRecommended || AdviceMarginal || AdviceNotNeeded || AdviceError;

    [ObservableProperty]
    public partial string MicResultDetail { get; set; } = "";

    public event EventHandler? MicrophoneNeeded;

    [RelayCommand]
    private async Task MeasureMicAsync()
    {
        if (IsMeasuringMic) return;
        MicrophoneNeeded?.Invoke(this, EventArgs.Empty);
        IsMeasuringMic = true;
        ClearMicResult();
        try
        {
            var capture = CaptureSettingsService.Instance.Current;
            MicLevelAssessment a = await new MicLevelTester()
                .MeasureAsync(capture.AudioInputEndpointId, capture.Preprocessing, capture.VoiceLevelDbfs);

            if (!a.HasSignal)
            {
                AdviceError = true;
                return;
            }

            int margin = (int)Math.Round(a.VoiceMarginDb);
            MicResultDetail = Loc.Format(
                margin >= 0 ? "RecordingPageMicResultAbove_Format" : "RecordingPageMicResultBelow_Format",
                (int)Math.Round(a.RawRmsDbfs),
                (int)Math.Round(a.ProcessedRmsDbfs),
                Math.Abs(margin));

            AdviceRecommended = a.Advice == PreprocessingAdvice.Recommended;
            AdviceMarginal    = a.Advice == PreprocessingAdvice.Marginal;
            AdviceNotNeeded   = a.Advice == PreprocessingAdvice.NotNeeded;
        }
        finally
        {
            IsMeasuringMic = false;
        }
    }

    private void ClearMicResult()
    {
        AdviceRecommended = false;
        AdviceMarginal    = false;
        AdviceNotNeeded   = false;
        AdviceError       = false;
        MicResultDetail   = "";
    }

    public RecordingViewModel()
    {
        _isSyncing = true;

        AudioInputEndpointId = new CaptureSettings().AudioInputEndpointId;
        ExclusiveMode = new CaptureSettings().ExclusiveMode;
        VoiceLevelDbfs = new CaptureSettings().VoiceLevelDbfs;
        PreprocessingEnabled = new PreprocessingSettings().Enabled;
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
