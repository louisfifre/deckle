using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Audio;

namespace Deckle.Transcription.Views;

public partial class TranscriptionViewModel
{
    [ObservableProperty]
    public partial int MaxRecordingDurationSeconds { get; set; }

    partial void OnMaxRecordingDurationSecondsChanged(int value)
    {
        if (_isSyncing) return;
        PushRecordingLimit();
    }

    private int _lastLimitMinutes = RecordingLimit.DefaultMinutes;

    public bool LimitRecordingDuration
    {
        get => RecordingLimit.IsLimited(MaxRecordingDurationSeconds);
        set
        {
            if (value == LimitRecordingDuration) return;
            if (value) MaxRecordingDurationSeconds = RecordingLimit.SecondsFor(_lastLimitMinutes);
            else
            {
                _lastLimitMinutes = RecordingLimit.MinutesToShow(MaxRecordingDurationSeconds, _lastLimitMinutes);
                MaxRecordingDurationSeconds = 0;
            }
        }
    }

    public double MaxRecordingDurationMinutes
    {
        get => RecordingLimit.MinutesToShow(MaxRecordingDurationSeconds, _lastLimitMinutes);
        set
        {
            if (double.IsNaN(value)) return;
            _lastLimitMinutes = RecordingLimit.Clamp((int)Math.Round(value));
            if (LimitRecordingDuration) MaxRecordingDurationSeconds = RecordingLimit.SecondsFor(_lastLimitMinutes);
            else OnPropertyChanged(nameof(MaxRecordingDurationMinutes));
        }
    }

    partial void OnMaxRecordingDurationSecondsChanged(int oldValue, int newValue)
    {
        if (newValue > 0) _lastLimitMinutes = RecordingLimit.MinutesToShow(newValue, _lastLimitMinutes);
        OnPropertyChanged(nameof(LimitRecordingDuration));
        OnPropertyChanged(nameof(MaxRecordingDurationMinutes));
    }

    private void PushRecordingLimit()
    {
        CaptureSettingsService.Instance.Current.MaxRecordingDurationSeconds = MaxRecordingDurationSeconds;
        CaptureSettingsService.Instance.Save();
    }
}
