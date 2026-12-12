using Deckle.Hosting.SelfCheck;
using Deckle.Vision;
using Microsoft.UI.Xaml;

namespace Deckle.Browser.App;

// The window's XAML content as the framework renders it, written beside a window
// capture as captures/browser-<page>-xaml.png, for the judges of the layout.
// Why: on 28 November from 06:11, Windows.Graphics.Capture returned a white frame
// for the off-screen window while the framework still drew it, so a judge saw
// nothing; this render does not depend on the system's composition. It does not
// draw the web page's pixels, nor the backdrop. When it fails, the cause is
// written to browser-<page>-xaml.error.txt instead, and the walk goes on.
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
            await File.WriteAllTextAsync(Path.ChangeExtension(png, ".error.txt"), $"{ex.GetType().Name}: {ex.Message}");
        }
    }
}
