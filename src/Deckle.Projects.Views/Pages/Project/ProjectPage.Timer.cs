using Microsoft.UI.Dispatching;

namespace Deckle.Projects.Views;

internal sealed partial class ProjectPage
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

    private DispatcherQueueTimer? _tick;

    private void StartTimer()
    {
        _tick = DispatcherQueue.CreateTimer();
        _tick.Interval = Tick;
        _tick.IsRepeating = true;
        _tick.Tick += (_, _) =>
        {
            ApplyActions();
            RecheckTerminalsIfStale();
        };
        _tick.Start();
    }

    private void StopTimer()
    {
        _tick?.Stop();
        _tick = null;
    }
}
