namespace Deckle.Shell.TaskbarCover;

public sealed partial class TaskbarCoverHost
{
    private void UpdateCover(CoverBand band, string reason)
    {
        bool active = _layoutKnown && !band.AppSuppressed && !band.TaskbarFocused
                   && !_systemSuspended;
        byte alpha = active ? TaskbarFade.AlphaFor(band.Level) : TaskbarFade.Opaque;
        ApplyTaskbarAlpha(band, alpha, reason);
    }

    private void ApplyTaskbarAlpha(CoverBand band, byte alpha, string reason)
    {
        bool wasFaded = band.Faded;
        int error = band.ApplyTaskbarAlpha(alpha);

        if (error != 0)
        {
            if (!_fadeFailureLogged)
            {
                DeckleShellTaskbarCoverSource.Log.FadeFailed(band.Index, error);
                _fadeFailureLogged = true;
            }
            return;
        }
        if (_fadeFailureLogged && alpha != TaskbarFade.Opaque)
        {
            DeckleShellTaskbarCoverSource.Log.FadeRecovered();
            _fadeFailureLogged = false;
        }

        if (band.Faded == wasFaded) return;
        if (band.Faded) DeckleShellTaskbarCoverSource.Log.TaskbarFaded(band.Index, reason);
        else            DeckleShellTaskbarCoverSource.Log.TaskbarRestored(band.Index, reason);
        PublishFaded();
    }

    private void RestoreAll(string reason)
    {
        foreach (var band in _bands) ApplyTaskbarAlpha(band, TaskbarFade.Opaque, reason);
    }

    private volatile IntPtr[] _fadedTaskbars = [];

    private void PublishFaded()
        => _fadedTaskbars = _bands.Where(b => b.Faded).Select(b => b.Taskbar).ToArray();

    private void OnProcessEnding(object? sender, EventArgs e)
    {
        foreach (var taskbar in _fadedTaskbars) TaskbarFade.Restore(taskbar);
    }

    public static void RestoreLeftovers()
    {
        foreach (var placement in TaskbarLocator.Locate()) TaskbarFade.Restore(placement.Taskbar);
    }
}
