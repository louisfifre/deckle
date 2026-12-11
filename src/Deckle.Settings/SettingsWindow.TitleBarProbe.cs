using System;
using Microsoft.UI.Dispatching;
using Deckle.Diagnostics;

namespace Deckle.Settings;

public sealed partial class SettingsWindow
{
    private DispatcherQueueTimer? _titleBarProbe;

    private const int TitleBarProbeDebounceMs = 300;

    private void InitializeTitleBarProbe()
    {
        _titleBarProbe = DispatcherQueue.CreateTimer();
        _titleBarProbe.Interval = TimeSpan.FromMilliseconds(TitleBarProbeDebounceMs);
        _titleBarProbe.IsRepeating = false;
        _titleBarProbe.Tick += (_, _) => EmitTitleBarLayout();
    }

    private void ScheduleTitleBarProbe()
    {
        if (_titleBarProbe is null) return;
        _titleBarProbe.Stop();
        _titleBarProbe.Start();
    }

    private void EmitTitleBarLayout()
    {
        double logsX = LogsButton.TransformToVisual(AppTitleBar)
            .TransformPoint(default).X;
        double scale = Content.XamlRoot?.RasterizationScale ?? 1.0;
        double insetRight = AppWindow.TitleBar.RightInset / scale;

        DeckleSettingsSource.Log.TitleBarLayout(
            (int)AppTitleBar.ActualWidth,
            (int)SearchZone.ActualWidth,
            (int)SearchBox.ActualWidth,
            (int)logsX,
            (int)LogsButton.ActualWidth,
            (int)insetRight,
            _searchPresentation.ToString());
    }
}
