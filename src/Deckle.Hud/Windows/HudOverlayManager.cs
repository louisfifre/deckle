using System;
using System.Collections.Generic;
using Microsoft.UI.Dispatching;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Settings;
using Deckle.Shell;

namespace Deckle.Hud;

public sealed class HudOverlayManager : IDisposable
{
    private const int GapDip = 12;

    private readonly HudWindow _mainHud;
    private readonly DispatcherQueue _dispatcher;
    private readonly CursorMovementSignal _cursorSignal;
    private readonly List<OverlayEntry> _entries = new();

    private bool _mainHudVisible;
    private bool _disposed;

    public HudOverlayManager(HudWindow mainHud, DispatcherQueue dispatcher, CursorMovementSignal cursorSignal)
    {
        _mainHud        = mainHud;
        _dispatcher     = dispatcher;
        _cursorSignal   = cursorSignal;
        _mainHudVisible = mainHud.IsMainHudShown;
        mainHud.MainHudVisibilityChanged += OnMainHudVisibilityChanged;
        AnimationPreference.Instance.Changed += OnAnimationPreferenceChanged;
    }

    public void Enqueue(int severity, string title, string body) => Show(severity, title, body, key: null);

    public void Pin(string key, int severity, string title, string body) => Show(severity, title, body, key);

    public void Unpin(string key)
    {
        if (_disposed) return;

        if (!_dispatcher.HasThreadAccess)
        {
            _dispatcher.TryEnqueueObserved(
                "ui-update", "overlay-manager",
                () => Unpin(key),
                "HUD", "overlay unpin");
            return;
        }

        if (_entries.Find(entry => entry.Key == key) is { } pinned)
            OnLifeTimerTick(pinned);
    }

    private void Show(int severity, string title, string body, string? key)
    {
        if (_disposed) return;

        if (!_dispatcher.HasThreadAccess)
        {
            _dispatcher.TryEnqueueObserved(
                "feedback-display", "overlay-manager",
                () => Show(severity, title, body, key),
                "HUD", "overlay enqueue");
            return;
        }

        if (severity < 1 && !SettingsService.Instance.Current.Overlay.Enabled)
        {
            DeckleHudSource.Log.HudDisplaySuppressed(
                "overlay", "Message", severity, "overlay_disabled");
            return;
        }

        if (key is not null && _entries.Exists(entry => entry.Key == key)) return;

        var window = new HudOverlayWindow(_cursorSignal);
        var hwnd = window.Hwnd;

        int newSlot = _entries.Count;
        var (xPx, yPx) = ComputeSlotPositionPx(newSlot);

        window.ApplyPayload(severity, title, body);
        window.ShowAt(xPx, yPx);

        WindowingProbe.EmitOverlaySlotAssigned(hwnd, newSlot);

        var slide = new WindowSlideAnimator(
            hwnd,
            _dispatcher,
            xPx,
            yPx,
            AnimationPreference.Instance.AnimationsEnabled);

        var lifeTimer = _dispatcher.CreateTimer();
        lifeTimer.Interval = HudWindow.FeedbackDuration(severity);
        lifeTimer.IsRepeating = false;

        var entry = new OverlayEntry(window, slide, lifeTimer, newSlot, severity) { Key = key };
        lifeTimer.Tick += (_, _) => OnLifeTimerTick(entry);

        window.FadeIn();
        if (key is null) lifeTimer.Start();

        _entries.Add(entry);
        DeckleHudSource.Log.OverlayCardChanged("shown", newSlot, severity, _entries.Count);

        Recompact();
    }

    private void OnMainHudVisibilityChanged(object? sender, bool visible)
    {
        if (_disposed) return;

        if (!_dispatcher.HasThreadAccess)
        {
            _dispatcher.TryEnqueueObserved(
                "ui-update", "overlay-manager",
                () => OnMainHudVisibilityChanged(sender, visible),
                "HUD", "main HUD visibility change");
            return;
        }

        if (_mainHudVisible == visible) return;
        _mainHudVisible = visible;
        Recompact();
    }

    private void OnAnimationPreferenceChanged(bool enabled)
    {
        if (_disposed) return;

        if (!_dispatcher.HasThreadAccess)
        {
            _dispatcher.TryEnqueueObserved(
                "ui-update", "overlay-manager",
                () => OnAnimationPreferenceChanged(enabled),
                "HUD", "animation preference change");
            return;
        }

        foreach (var entry in _entries)
            entry.Slide.SetAnimationsEnabled(enabled);
    }

    private void OnLifeTimerTick(OverlayEntry entry)
    {
        if (_disposed) return;
        if (entry.IsExpiring) return;

        entry.IsExpiring = true;
        entry.LifeTimer.Stop();

        entry.Window.FadeOut(onComplete: () =>
        {
            entry.Slide.Cancel();
            CloseCard(entry, "overlay-expiry");
            _entries.Remove(entry);
            DeckleHudSource.Log.OverlayCardChanged(
                "closed", entry.SlotIndex, entry.Severity, _entries.Count);
            Recompact();
        });
    }

    private static void CloseCard(OverlayEntry entry, string what)
    {
        try { entry.Window.ForceClose(); }
        catch (Exception ex)
        {
            DeckleHudSource.Log.CleanupFailed(what, ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private void Recompact()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            if (entry.IsExpiring) continue;

            int newSlot = i;
            var (xPx, yPx) = ComputeSlotPositionPx(newSlot);

            if (entry.SlotIndex != newSlot ||
                entry.Slide.CurrentX != xPx ||
                entry.Slide.CurrentY != yPx)
            {
                bool slotChanged = entry.SlotIndex != newSlot;
                entry.SlotIndex = newSlot;
                entry.Slide.SlideTo(xPx, yPx);

                if (slotChanged)
                {
                    WindowingProbe.EmitOverlaySlotAssigned(entry.Window.Hwnd, newSlot);
                }
            }
        }
    }

    private (int X, int Y) ComputeSlotPositionPx(int slot)
    {
        var mainRect = _mainHud.GetRectPx();
        double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_mainHud.Hwnd));

        int gapPx = Dpi.ToPixels(GapDip, scale);
        int stride = gapPx + mainRect.Height;

        int offset = slot + (_mainHudVisible ? 1 : 0);

        string position = SettingsService.Instance.Current.Overlay.Position ?? "";
        bool isTop = position.StartsWith("Top", StringComparison.Ordinal);

        int y = isTop
            ? mainRect.Y + offset * stride
            : mainRect.Y - offset * stride;

        return (mainRect.X, y);
    }

    public void KeepOnTop()
    {
        foreach (var entry in _entries) entry.Window.KeepOnTop();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _mainHud.MainHudVisibilityChanged -= OnMainHudVisibilityChanged;
        AnimationPreference.Instance.Changed -= OnAnimationPreferenceChanged;

        int remaining = _entries.Count;
        foreach (var entry in _entries)
        {
            entry.LifeTimer.Stop();
            entry.Slide.Cancel();
            CloseCard(entry, "overlay-shutdown");
            DeckleHudSource.Log.OverlayCardChanged(
                "closed", entry.SlotIndex, entry.Severity, --remaining);
        }
        _entries.Clear();
    }

    private sealed class OverlayEntry
    {
        public HudOverlayWindow     Window    { get; }
        public WindowSlideAnimator  Slide     { get; }
        public DispatcherQueueTimer LifeTimer { get; }
        public int                  SlotIndex { get; set; }
        public bool                 IsExpiring { get; set; }
        public string?              Key       { get; init; }

        public int                  Severity  { get; }

        public OverlayEntry(
            HudOverlayWindow window,
            WindowSlideAnimator slide,
            DispatcherQueueTimer lifeTimer,
            int slotIndex,
            int severity)
        {
            Window    = window;
            Slide     = slide;
            LifeTimer = lifeTimer;
            SlotIndex = slotIndex;
            Severity  = severity;
        }
    }
}
