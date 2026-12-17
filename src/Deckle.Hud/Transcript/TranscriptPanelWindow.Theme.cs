using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Hud;

public sealed partial class TranscriptPanelWindow
{
    private ElementTheme _lastTheme;
    private ThemeFollowCheck? _themeCheck;

    private void WireThemeTracking()
    {
        _themeCheck = new ThemeFollowCheck(this, "transcript", ReportTheme);
        if (Content is not FrameworkElement root) return;
        _lastTheme = root.ActualTheme;
        root.ActualThemeChanged += OnRootActualThemeChanged;
    }

    private void ReportTheme()
        => SurfaceThemeProbe.Emit("transcript-panel", this, TranscriptText.Foreground, SeparatorBrushSource.Foreground);

    private void OnRootActualThemeChanged(FrameworkElement sender, object args)
    {
        ElementTheme to = sender.ActualTheme;
        if (to == _lastTheme) return;
        string source = ThemeRequestSourceProbe.Consume() ?? "system";
        DeckleThemeSource.Log.ThemeChanged("transcript", _lastTheme.ToString(), to.ToString(), source);
        _lastTheme = to;

        ApplyFadeBrush();
        if (_text.Length > 0) ApplyBlocks();
    }

    private void ApplyFadeBrush()
    {
        if (TranscriptText.Foreground is not SolidColorBrush text) return;
        Windows.UI.Color end = text.Color;
        Windows.UI.Color start = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast
            ? end
            : Windows.UI.Color.FromArgb(0, end.R, end.G, end.B);

        TranscriptFadeText.Foreground = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 1),
            GradientStops =
            {
                new GradientStop { Offset = 0, Color = start },
                new GradientStop { Offset = 1, Color = end },
            },
        };
    }
}
