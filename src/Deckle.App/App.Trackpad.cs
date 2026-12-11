using Deckle.Input;
using Deckle.Input.Trackpad;

namespace Deckle.App;

public partial class App
{
    private RawInputHost? _inputHost;
    private TrackpadEngine? _trackpadEngine;

    private bool _trackpadHostFailureReported;

    private void InitializeTrackpad()
    {
        _inputHost = new RawInputHost();
        _trackpadEngine = new TrackpadEngine(_inputHost);

        TrackpadSettingsService.Instance.Changed += ReconcileTrackpad;
        ReconcileTrackpad();
    }

    private void ReconcileTrackpad()
    {
        if (_inputHost is null || _trackpadEngine is null) return;

        bool needsFrames = TrackpadSettingsService.Instance.Current.Enabled;

        bool inputAvailable = !needsFrames || _inputHost.Start();
        if (!inputAvailable && !_trackpadHostFailureReported)
        {
            DeckleAppSource.Log.InputConsumerUnavailable("trackpad", "host_start_failed");
            _trackpadHostFailureReported = true;
        }
        else if (inputAvailable && needsFrames)
        {
            _trackpadHostFailureReported = false;
        }

        if (needsFrames && inputAvailable) _trackpadEngine.Start();
        else                               _trackpadEngine.Stop();

        if (!needsFrames) _inputHost.Stop();
    }

    private void ShutdownTrackpad()
    {
        _trackpadEngine?.Dispose();
        _inputHost?.Dispose();
    }
}
