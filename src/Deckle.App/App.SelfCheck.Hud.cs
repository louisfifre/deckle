using Deckle.Hosting;
using Deckle.Hosting.SelfCheck;
using Deckle.Hud;
using Deckle.Shell;
using Deckle.Vision;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.App;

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

        using var host = new MessageOnlyHost();
        using var signal = new CursorMovementSignal(host.Hwnd);
        var hud = new HudWindow(signal);
        var panel = new TranscriptPanelWindow(signal);
        WindowTheme.Apply(hud);
        WindowTheme.Apply(panel);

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

    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
