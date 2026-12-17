using Deckle.Diagnostics;
using Deckle.Vision;
using static Deckle.Shell.TaskbarCover.TaskbarCoverNativeMethods;

namespace Deckle.Shell.TaskbarCover;

public sealed partial class TaskbarCoverHost
{
    private static readonly UIntPtr UnderlaySoonTimer = 2;
    private const uint UnderlaySoonMs = 16;

    private bool _underlaySoonPending;
    private IntPtr _taskView;
    private const long UnderlaySettleMs = 250;
    private long _underlaySettleUntil;
    private bool _underlayFailureLogged;
    private int _underlayFrameClock;
    private bool _underlayMotionRunning;
    private int _edgeReaderGeneration;

    private void ScheduleUnderlayRefresh()
    {
        if (_underlaySoonPending) return;
        _underlaySoonPending = true;
        SetTimer(_hwnd, UnderlaySoonTimer, UnderlaySoonMs, IntPtr.Zero);
    }

    private void OnUnderlayTimer(UIntPtr id)
    {
        if (id != UnderlaySoonTimer) return;
        KillTimer(_hwnd, UnderlaySoonTimer);
        _underlaySoonPending = false;
        RefreshUnderlays("window_moved");
    }

    private void OnUnderlayFrame()
    {
        long now = Environment.TickCount64;
        foreach (var band in _bands) band.Underlay?.Tick(now);
        KeepUnderlayMotion();
    }

    private void RefreshUnderlays(string reason)
    {
        _taskView = TaskbarUnderlay.FindTaskView(_taskView);
        bool taskView = _taskView != IntPtr.Zero;
        foreach (var band in _bands) RefreshUnderlay(band, reason, taskView);
        KeepUnderlayMotion();
        if (taskView || Environment.TickCount64 < _underlaySettleUntil) ScheduleUnderlayRefresh();
    }

    private void KeepUnderlayMotion()
    {
        bool moving = _bands.Any(b => b.Underlay is { Animating: true });
        if (moving == _underlayMotionRunning) return;
        _underlayMotionRunning = moving;
        int generation = Interlocked.Increment(ref _underlayFrameClock);
        if (moving) StartFrameClock(_hwnd, generation);
    }

    private void StopUnderlayMotion()
    {
        _underlayMotionRunning = false;
        Interlocked.Increment(ref _underlayFrameClock);
    }

    private void StartFrameClock(IntPtr hwnd, int generation)
    {
        var clock = new Thread(() =>
        {
            while (Volatile.Read(ref _underlayFrameClock) == generation)
            {
                if (DwmFlush() != 0) Thread.Sleep(8);
                if (Volatile.Read(ref _underlayFrameClock) != generation) break;
                PostMessage(hwnd, WM_APP_UNDERLAY_FRAME, IntPtr.Zero, IntPtr.Zero);
            }
        })
        {
            IsBackground = true,
            Name = "Deckle.TaskbarCover.UnderlayFrames",
        };
        clock.Start();
    }

    private void RefreshUnderlay(CoverBand band, string reason, bool taskView)
    {
        bool possible = _layoutKnown && !_systemSuspended && !band.AppSuppressed && !taskView;
        IntPtr app = possible ? TaskbarUnderlay.FindMaximizedApp(band.Monitor, band.MonitorRect) : IntPtr.Zero;
        bool animate = (possible || taskView) && _animationsEnabled();

        if (app == IntPtr.Zero)
        {
            StopEdgeReader(band);
            if (band.Underlay is not { } underlay) return;
            bool wasVisible = underlay.Visible;
            UpdateUnderlay(band, underlay, IntPtr.Zero, underlay.Color, false, animate, !taskView);
            if (wasVisible) DeckleShellTaskbarCoverSource.Log.UnderlayHidden(band.Index, reason);
            return;
        }

        var shown = band.Underlay ??= new TaskbarUnderlay(ClassName, _hInstance);
        bool visible = shown.Visible;
        if (app != band.EdgeReaderApp) StartEdgeReader(band, app);

        uint color = visible ? shown.Color : TaskbarUnderlay.ThemeBase();
        bool blur = visible && shown.EdgeVaried && TaskbarUnderlay.ShowsBackdrop(app);
        UpdateUnderlay(band, shown, app, color, blur, animate, desktopsShown: true);
        if (!visible && shown.Visible) DeckleShellTaskbarCoverSource.Log.UnderlayShown(band.Index, reason);
    }

    private void UpdateUnderlay(CoverBand band, TaskbarUnderlay underlay, IntPtr app, uint color, bool blur, bool animate, bool desktopsShown)
    {
        int error = underlay.Update(app, band.Rect, color, blur, animate, desktopsShown);
        if (error != 0)
        {
            if (!_underlayFailureLogged)
            {
                DeckleShellTaskbarCoverSource.Log.UnderlayFailed(band.Index, error);
                _underlayFailureLogged = true;
            }
            return;
        }
        if (_underlayFailureLogged)
        {
            DeckleShellTaskbarCoverSource.Log.UnderlayRecovered();
            _underlayFailureLogged = false;
        }
    }

    private void StartEdgeReader(CoverBand band, IntPtr app)
    {
        StopEdgeReader(band);
        band.EdgeReaderApp = app;
        int generation = ++_edgeReaderGeneration & 0xFFFF;
        band.EdgeReaderGeneration = generation;
        var side = band.Edge switch
        {
            TaskbarEdge.Left  => WindowEdgeReader.Side.Left,
            TaskbarEdge.Top   => WindowEdgeReader.Side.Top,
            TaskbarEdge.Right => WindowEdgeReader.Side.Right,
            _                 => WindowEdgeReader.Side.Bottom,
        };
        IntPtr hwnd = _hwnd;
        IntPtr where = (IntPtr)((band.Index << 16) | generation);
        long last = -1;
        try
        {
            band.EdgeReader = WindowEdgeReader.Start(app, side, pixels =>
            {
                uint color = EdgeColor.Dominant(pixels, out double share);
                long packed = color | (share < EdgeColor.PlainShare ? 1L << 24 : 0);
                if (packed == last) return;
                last = packed;
                PostMessage(hwnd, WM_APP_UNDERLAY_EDGE, (IntPtr)packed, where);
            });
        }
        catch (Exception ex)
        {
            DeckleShellTaskbarCoverSource.Log.UnderlayEdgeReadFailed(band.Index, ExceptionTypeName.Of(ex));
        }
    }

    private static void StopEdgeReader(CoverBand band)
    {
        band.EdgeReader?.Dispose();
        band.EdgeReader = null;
        band.EdgeReaderApp = IntPtr.Zero;
    }

    private void OnUnderlayEdge(IntPtr wParam, IntPtr lParam)
    {
        int index = (int)((long)lParam >> 16), generation = (int)((long)lParam & 0xFFFF);
        var band = _bands.FirstOrDefault(b => b.Index == index);
        if (band is null || band.EdgeReaderGeneration != generation) return;
        if (band.Underlay is not { Visible: true } underlay || underlay.App != band.EdgeReaderApp) return;

        long packed = (long)wParam;
        uint color = (uint)(packed & 0xFFFFFF);
        underlay.EdgeVaried = (packed >> 24 & 1) != 0;
        bool blur = underlay.EdgeVaried && TaskbarUnderlay.ShowsBackdrop(underlay.App);
        UpdateUnderlay(band, underlay, underlay.App, color, blur, _animationsEnabled(), desktopsShown: true);
        KeepUnderlayMotion();
    }

    private void OnThemeChanged()
    {
        uint color = TaskbarUnderlay.ThemeBase();
        foreach (var band in _bands)
        {
            if (band.Underlay is not { Visible: true } underlay) continue;
            UpdateUnderlay(band, underlay, underlay.App, color, blur: false, _animationsEnabled(), desktopsShown: true);
            StartEdgeReader(band, underlay.App);
        }
        KeepUnderlayMotion();
    }

    private static void DisposeUnderlay(CoverBand band)
    {
        StopEdgeReader(band);
        band.Underlay?.Dispose();
        band.Underlay = null;
    }

    private bool TryPaintUnderlay(IntPtr hwnd, IntPtr hdc)
    {
        foreach (var band in _bands)
            if (band.Underlay?.TryPaint(hwnd, hdc) == true) return true;
        return false;
    }
}
