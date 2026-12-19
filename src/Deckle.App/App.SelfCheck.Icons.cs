using Deckle.App.SelfCheck;
using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using WinRT.Interop;

namespace Deckle.App;

public partial class App
{
    private const int ExeIconSize = 48;

    private async Task CaptureTaskbarIconsAsync(SelfCheckReport report, string captures, string outputFolder)
    {
        var windows = new List<(string Name, Func<Microsoft.UI.Xaml.Window> Window)>
        {
            ("settings", EnsureSettingsWindow),
            ("log", EnsureLogWindow),
            ("transcribe-rewrite", EnsureTranscribeRewriteWindow),
        };
        foreach ((string name, Func<Microsoft.UI.Xaml.Window> window) in windows)
        {
            nint hwnd = WindowNative.GetWindowHandle(window());
            report.Surfaces.Add(await PhotographIconAsync(
                IconImage.WindowIcon(hwnd), owned: false, name, $"The icon the {name} window gives the taskbar",
                captures, outputFolder));
        }

        string exe = Environment.ProcessPath ?? "";
        report.Surfaces.Add(await PhotographIconAsync(
            IconImage.ExeIcon(exe, ExeIconSize), owned: true, "exe", "The icon embedded in Deckle.exe",
            captures, outputFolder));
        report.Save(outputFolder);
    }

    private static async Task<SelfCheckSurface> PhotographIconAsync(
        nint icon, bool owned, string page, string label, string captures, string outputFolder)
    {
        if (icon == 0)
            return new SelfCheckSurface("icons", page, label, true, 0, null, Technique: "icon", Error: "no icon");
        try
        {
            string path = Path.Combine(captures, $"icons-{page}.png");
            int side = await IconImage.SaveAsync(icon, path);
            return new SelfCheckSurface("icons", page, label, true, 0, Path.GetRelativePath(outputFolder, path),
                Technique: "icon", Width: side, Height: side);
        }
        catch (Exception ex)
        {
            return new SelfCheckSurface("icons", page, label, true, 0, null, Technique: "icon",
                Error: $"{ExceptionTypeName.Of(ex)}: {ex.Message}");
        }
        finally
        {
            if (owned) IconImage.Destroy(icon);
        }
    }
}
