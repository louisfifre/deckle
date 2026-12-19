using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Vision;
using Microsoft.UI.Xaml;

namespace Deckle.Browser.App;

internal static class WindowRender
{
    public static async Task WriteAsync(InterfaceCaptureRun run, Window window, string page)
    {
        string png = Path.Combine(run.Directory, $"browser-{page}-xaml.png");
        try
        {
            await InstrumentWork.CaptureWindowContentAsync(window, png);
        }
        catch (Exception ex)
        {
            await File.WriteAllTextAsync(Path.ChangeExtension(png, ".error.txt"), $"{ExceptionTypeName.Of(ex)}: {ex.Message}");
        }
    }
}
