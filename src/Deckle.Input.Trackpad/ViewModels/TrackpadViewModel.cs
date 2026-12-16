using CommunityToolkit.Mvvm.ComponentModel;

namespace Deckle.Input.Trackpad;

public partial class TrackpadViewModel : ObservableObject
{
    private bool _isSyncing;

    [ObservableProperty]
    public partial bool Enabled { get; set; }

    [ObservableProperty]
    public partial double DragSpeed { get; set; }

    [ObservableProperty]
    public partial double PressDelayMs { get; set; }

    [ObservableProperty]
    public partial double PressDistancePx { get; set; }

    partial void OnPressDistancePxChanged(double value)
    {
        if (_isSyncing) return;
        Push();
    }

    partial void OnEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        Push();
    }

    partial void OnDragSpeedChanged(double value)
    {
        if (_isSyncing) return;
        Push();
    }

    partial void OnPressDelayMsChanged(double value)
    {
        if (_isSyncing) return;
        Push();
    }

    public TrackpadViewModel()
    {
        _isSyncing = true;
        Load();
    }

    public void Load()
    {
        _isSyncing = true;
        try
        {
            var s = TrackpadSettingsService.Instance.Current;
            Enabled = s.Enabled;
            DragSpeed = s.DragSpeed;
            PressDelayMs = s.PressDelayMs;
            PressDistancePx = s.PressDistancePx;
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void Push()
    {
        var s = TrackpadSettingsService.Instance.Current;
        s.Enabled = Enabled;
        s.DragSpeed = Math.Round(DragSpeed, 2);
        s.PressDelayMs = Math.Round(PressDelayMs);
        s.PressDistancePx = Math.Round(PressDistancePx);
        TrackpadSettingsService.Instance.Save();
    }
}
