using Microsoft.UI.Xaml;

namespace Deckle.Hud;

public sealed partial class HudWindow : Window
{
    private const int CONTENT_FADE_MS = FADE_IN_MS / 2;

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _contentSwapTimer;
    private Action? _pendingContent;

    private void ApplyContentTransition(bool animationsEnabled)
    {
        RootGrid.OpacityTransition = animationsEnabled
            ? new ScalarTransition { Duration = TimeSpan.FromMilliseconds(CONTENT_FADE_MS) }
            : null;
        if (!animationsEnabled && _pendingContent is not null)
            CompleteContentSwap();
    }

    private void SwapContent(Action apply, bool crossFade)
    {
        if (!crossFade && _pendingContent is null)
        {
            apply();
            RootGrid.Opacity = 1;
            return;
        }

        _pendingContent = apply;
        if (_contentSwapTimer?.IsRunning == true) return;

        RootGrid.Opacity = 0;
        _contentSwapTimer ??= DispatcherQueue.CreateTimer();
        _contentSwapTimer.Interval = TimeSpan.FromMilliseconds(CONTENT_FADE_MS);
        _contentSwapTimer.IsRepeating = false;
        _contentSwapTimer.Tick -= OnContentSwapMidpoint;
        _contentSwapTimer.Tick += OnContentSwapMidpoint;
        _contentSwapTimer.Start();
    }

    private void OnContentSwapMidpoint(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
        => CompleteContentSwap();

    private void CompleteContentSwap()
    {
        _contentSwapTimer?.Stop();
        var apply = _pendingContent;
        _pendingContent = null;
        apply?.Invoke();
        RootGrid.Opacity = 1;
    }

    private void CancelContentSwap()
    {
        _contentSwapTimer?.Stop();
        _pendingContent = null;
    }
}
