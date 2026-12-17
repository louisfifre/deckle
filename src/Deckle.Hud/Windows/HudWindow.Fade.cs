using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Shell;

namespace Deckle.Hud;

public sealed partial class HudWindow : Window
{
    private bool _fadeInPending;
    private byte _fadeFrom;
    private Action? _fadeOutComplete;

    private bool IsFadingOut => _fadeOutComplete is not null;

    private void StartFadeIn(byte target, bool activateProximityOnComplete)
    {
        byte fromAlpha = IsFadingOut ? _currentAlpha : (byte)0;
        _fadeOutComplete = null;
        _fadeTimer?.Stop();
        EndFadeIn("cancelled");
        DisableProximity();
        SetAlphaImmediate(fromAlpha);
        _fadeTarget = target;
        _fadeInActivateProximityOnComplete = activateProximityOnComplete;
        StartFadeTimer(fromAlpha);

        DeckleHudSource.Log.FadeInStarted("hud", FADE_IN_MS, fromAlpha, target);
        _fadeInPending = true;
    }

    private void StartFadeOut(Action onComplete)
    {
        _fadeTimer?.Stop();
        EndFadeIn("cancelled");
        DisableProximity();
        _fadeTarget = 0;
        _fadeInActivateProximityOnComplete = false;
        _fadeOutComplete = onComplete;
        StartFadeTimer(_currentAlpha);
    }

    private void StartFadeTimer(byte fromAlpha)
    {
        _fadeFrom = fromAlpha;
        _fadeStartUtc = DateTime.UtcNow;
        _fadeTimer ??= DispatcherQueue.CreateTimer();
        _fadeTimer.Interval = TimeSpan.FromMilliseconds(16);
        _fadeTimer.IsRepeating = true;
        _fadeTimer.Tick -= OnFadeTick;
        _fadeTimer.Tick += OnFadeTick;
        _fadeTimer.Start();
    }

    private void EndFadeIn(string outcome)
    {
        if (!_fadeInPending) return;
        _fadeInPending = false;
        int elapsedMs = (int)(DateTime.UtcNow - _fadeStartUtc).TotalMilliseconds;
        DeckleHudSource.Log.FadeInEnded("hud", outcome, elapsedMs, _currentAlpha);
    }

    private void OnFadeTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        var elapsed = (DateTime.UtcNow - _fadeStartUtc).TotalMilliseconds;
        var t = Math.Clamp(elapsed / FADE_IN_MS, 0.0, 1.0);

        var oneMinusT = 1.0 - t;
        var eased = 1.0 - (oneMinusT * oneMinusT * oneMinusT);

        var alpha = (byte)Math.Clamp(Math.Round(_fadeFrom + (_fadeTarget - _fadeFrom) * eased), 0, 255);
        SetAlphaImmediate(alpha);

        if (t >= 1.0) CompleteFade();
    }

    private void CompleteFade()
    {
        _fadeTimer?.Stop();
        SetAlphaImmediate(_fadeTarget);
        var fadeOutComplete = _fadeOutComplete;
        _fadeOutComplete = null;
        if (fadeOutComplete is not null)
        {
            fadeOutComplete();
            return;
        }

        EndFadeIn("completed");
        if (_fadeInActivateProximityOnComplete &&
            Settings.SettingsService.Instance.Current.Overlay.FadeOnProximity)
        {
            EnableProximity();
        }
    }

    private void CancelFadeIn()
    {
        _fadeTimer?.Stop();
        _fadeOutComplete = null;
        EndFadeIn("cancelled");
    }

    private void CompleteFadeInImmediately()
    {
        if (_fadeTimer?.IsRunning != true) return;
        CompleteFade();
    }
}
