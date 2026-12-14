using Deckle.Hosting;
using Deckle.Hosting.SelfCheck;
using Deckle.Hud;
using Deckle.Shell;
using Deckle.Vision;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.App;

// The HUD and the transcript panel in the self-check: the HUD showing
// "Copied", then the panel beside it with a short sample take, each
// photographed as DWM composes it, Mica included. Both are placed in a work
// area off every monitor (HudWindow.WorkArea), so nothing appears on the
// person's desktop. They take their cursor signal from a message-only host of
// this run, as the resident app's take theirs from its own.
public partial class App
{
    private const string HudSampleText =
        "The live transcript sits beside the HUD while you speak. " +
        "Older lines leave through the top as new ones arrive.";

    private async Task CaptureHudAsync(SelfCheckReport report, InterfaceCaptureRun run, string outputFolder)
    {
        var offscreen = new Windows.Graphics.RectInt32(
            GetSystemMetrics(SM_XVIRTUALSCREEN) - 8000,
            GetSystemMetrics(SM_YVIRTUALSCREEN),
            1920, 1080);
        HudWindow.WorkArea = () => offscreen;

        // Both are disposed at the end of the step: the signal's raw-input sink
        // and the host's window would otherwise outlive it, still taking the
        // mouse's WM_INPUT (MessageOnlyHostBugNotes.md).
        using var host = new MessageOnlyHost();
        using var signal = new CursorMovementSignal(host.Hwnd);
        var hud = new HudWindow(signal);
        var panel = new TranscriptPanelWindow(signal);
        // The theme of this run's settings, as the resident app gives its own HUD.
        WindowTheme.Apply(hud);
        WindowTheme.Apply(panel);

        hud.ShowRecording();
        await Task.Delay(600);
        var chrono = (Microsoft.UI.Xaml.FrameworkElement)hud.Content;
        var tones = new List<Windows.UI.Color>();
        foreach (var theme in new[] { Microsoft.UI.Xaml.ElementTheme.Light, Microsoft.UI.Xaml.ElementTheme.Dark })
        {
            chrono.RequestedTheme = theme;
            await Task.Delay(500);
            tones.Add(ClockDigitColor(chrono));
        }
        chrono.RequestedTheme = WindowTheme.Current;
        if (tones[0] == tones[1])
            throw new InvalidOperationException("The HUD clock kept one colour from light to dark theme.");

        // "Copied" stays two seconds: the image is taken inside them.
        hud.ShowCopied();
        await Task.Delay(600);
        report.Surfaces.Add(await CaptureWindowFrameAsync(run, hud, "hud", "copied", null, loaded: true, ms: 0));

        panel.BeginTake();
        panel.SetText(HudSampleText, revised: false);
        await Task.Delay(600);
        report.Surfaces.Add(await CaptureWindowFrameAsync(run, panel, "hud", "transcript-panel", null, loaded: true, ms: 0));
        report.Save(outputFolder);

        panel.Hide();
        hud.Hide();
    }

    private static Windows.UI.Color ClockDigitColor(Microsoft.UI.Xaml.DependencyObject node)
    {
        if (node is Microsoft.UI.Xaml.Controls.TextBlock { Name: "Min1" } digit)
            return ((Microsoft.UI.Xaml.Media.SolidColorBrush)digit.Foreground).Color;
        for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var found = ClockDigitColor(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i));
            if (found != default) return found;
        }
        return default;
    }

    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
