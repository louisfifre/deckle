using Deckle.Shell.TaskbarCover;

namespace Deckle.App;

public partial class App
{
    private TaskbarCoverHost? _taskbarCover;

    private void InitializeTaskbarCover()
    {
        _taskbarCover = new TaskbarCoverHost(_foregroundWatcher!,
            () => Deckle.Hud.AnimationPreference.Instance.AnimationsEnabled);

        if (!TaskbarCoverSettingsService.Instance.Current.Enabled)
            TaskbarCoverHost.RestoreLeftovers();

        TaskbarCoverSettingsService.Instance.Changed += ReconcileTaskbarCover;
        ReconcileTaskbarCover();
    }

    private void ReconcileTaskbarCover()
    {
        if (_taskbarCover is null) return;

        TaskbarCoverSettings settings = TaskbarCoverSettingsService.Instance.Current;
        _taskbarCover.ApproachDistanceDip = settings.ApproachDistanceDip;

        if (settings.Enabled) _taskbarCover.Start();
        else                  _taskbarCover.Stop();
    }

    private void ShutdownTaskbarCover()
    {
        TaskbarCoverSettingsService.Instance.Changed -= ReconcileTaskbarCover;
        TaskbarCoverSettingsService.Instance.Flush();
        _taskbarCover?.Dispose();
    }
}
