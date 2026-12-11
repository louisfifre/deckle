using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Settings;

namespace Deckle.Transcription.Views;

public partial class TranscriptionViewModel
{
    [ObservableProperty]
    public partial bool OverlayEnabled { get; set; }

    [ObservableProperty]
    public partial bool OverlayFadeOnProximity { get; set; }

    [ObservableProperty]
    public partial string OverlayPosition { get; set; }

    partial void OnOverlayEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        PushBehaviourToSettings();
    }

    partial void OnOverlayFadeOnProximityChanged(bool value)
    {
        if (_isSyncing) return;
        PushBehaviourToSettings();
    }

    [ObservableProperty]
    public partial string TranscriptPanelSide { get; set; }

    partial void OnOverlayPositionChanged(string value)
    {
        if (_isSyncing) return;
        PushBehaviourToSettings();
    }

    partial void OnTranscriptPanelSideChanged(string value)
    {
        if (_isSyncing) return;
        PushBehaviourToSettings();
    }

    private static string NormalizeTranscriptPanelSide(string? side) =>
        side == "Left" ? "Left" : "Right";

    private void PushBehaviourToSettings()
    {
        var shell = SettingsService.Instance.Current;
        shell.Overlay.Enabled = OverlayEnabled;
        shell.Overlay.FadeOnProximity = OverlayFadeOnProximity;
        shell.Overlay.Position = OverlayPosition;
        shell.Overlay.TranscriptPanelSide = TranscriptPanelSide;
        SettingsService.Instance.Save();
    }
}

