using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;

namespace Deckle.Audio.Views;

public partial class RecordingViewModel
{
    private readonly ListeningTester _listeningTester = new();
    private ListeningTake? _listeningTake;

    [ObservableProperty]
    public partial bool IsRecordingListeningTake { get; set; }

    [ObservableProperty]
    public partial bool HasListeningTake { get; set; }

    [ObservableProperty]
    public partial bool ListeningTestFailed { get; set; }

    [RelayCommand]
    private async Task RecordListeningTakeAsync()
    {
        if (IsRecordingListeningTake) return;
        MicrophoneNeeded?.Invoke(this, EventArgs.Empty);
        ListeningTestFailed = false;
        IsRecordingListeningTake = true;
        try
        {
            ListeningTake? take = await _listeningTester.RecordAsync(
                CaptureSettingsService.Instance.Current.AudioInputEndpointId);
            if (take is not null) _listeningTake = take;
            HasListeningTake = _listeningTake is not null;
            ListeningTestFailed = take is null;
        }
        finally
        {
            IsRecordingListeningTake = false;
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task PlayListeningVariantAsync(double strength)
    {
        if (_listeningTake is null) return;
        float[] samples = _listeningTake.Render(
            strength, CaptureSettingsService.Instance.Current.Preprocessing);
        bool played = await _listeningTester.PlayAsync(samples);
        ListeningTestFailed = !played;
    }

    public void StopListeningPlayback() => _listeningTester.StopPlayback();
}
