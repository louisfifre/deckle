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

        // Past the theme check every show schedules (ThemeFollowCheck), which
        // would put back the theme this step forces.
        hud.ShowRecording();
        await Task.Delay(1500);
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
        await Task.Delay(1500);

        // A target wrapper nothing holds is gone before the switches, as in a
        // resident run long after the windows were created.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        using var survived = new SurvivedExceptionWatch();
        await AssertThemeFollowsAsync(hud, "hud, hidden", survived);
        await AssertThemeFollowsAsync(panel, "transcript panel, hidden", survived);
        hud.ShowRecording();
        panel.BeginTake();
        panel.SetText(HudSampleText, revised: false);
        await Task.Delay(1500);
        await AssertThemeFollowsAsync(hud, "hud, shown", survived);
        await AssertThemeFollowsAsync(panel, "transcript panel, shown", survived);
        panel.Hide();
        hud.Hide();
    }

    private static async Task AssertThemeFollowsAsync(Microsoft.UI.Xaml.Window window, string surface, SurvivedExceptionWatch survived)
    {
        var root = (Microsoft.UI.Xaml.FrameworkElement)window.Content;
        var backdrop = (ActiveMicaBackdrop)window.SystemBackdrop;
        int changes = 0;
        void Count(Microsoft.UI.Xaml.FrameworkElement sender, object args) => changes++;
        root.ActualThemeChanged += Count;
        try
        {
            for (int i = 0; i < 3; i++)
            {
                var to = root.ActualTheme == Microsoft.UI.Xaml.ElementTheme.Light
                    ? Microsoft.UI.Xaml.ElementTheme.Dark
                    : Microsoft.UI.Xaml.ElementTheme.Light;
                int before = changes;
                root.RequestedTheme = to;
                await Task.Delay(300);
                string material = backdrop.Theme.ToString();
                if (changes == before)
                    throw new InvalidOperationException($"{surface}: no ActualThemeChanged after switching to {to}.");
                if (material != root.ActualTheme.ToString())
                    throw new InvalidOperationException($"{surface}: the material stayed {material} under content in {root.ActualTheme}.");
                if (survived.Count > 0)
                    throw new InvalidOperationException($"{surface}: {survived.Count} survived exception(s) during the switch to {to}.");
            }
        }
        finally
        {
            root.ActualThemeChanged -= Count;
            root.RequestedTheme = WindowTheme.Current;
        }
    }

    private sealed class SurvivedExceptionWatch : System.Diagnostics.Tracing.EventListener
    {
        private int _count;
        public int Count => Volatile.Read(ref _count);

        protected override void OnEventSourceCreated(System.Diagnostics.Tracing.EventSource source)
        {
            if (source.Name == DeckleAppSource.Log.Name)
                EnableEvents(source, System.Diagnostics.Tracing.EventLevel.Verbose);
        }

        protected override void OnEventWritten(System.Diagnostics.Tracing.EventWrittenEventArgs e)
        {
            if (e.EventId is DeckleAppSource.EvtSurvivedException or DeckleAppSource.EvtSurvivedExceptionRepeated)
                Interlocked.Increment(ref _count);
        }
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
