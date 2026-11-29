using Deckle.Vision;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace Deckle.Hosting.SelfCheck;

// How a self-check photographs a window, shared by every executable of the
// suite so the published Deckle and each separate app take the same image of
// the same view: the window as DWM composed it, or its XAML content when DWM
// gave nothing; a popup left open by a walk closed before the image; a wait
// until the content has loaded.
public static class SelfCheckCapture
{
    // Creates a window through `ensure`, shows it off screen, waits for it,
    // and photographs it as it opens.
    public static async Task OpenAndCaptureAsync(
        SelfCheckReport report,
        InterfaceCaptureRun run,
        string outputFolder,
        string name,
        Func<Window> ensure)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Window window = ensure();
        OffscreenWindow.ShowInactive(window);
        bool loaded = await WaitUntilLoadedAsync(window);
        (int closed, int left) = loaded ? await CloseTransientPopupsAsync(window) : (0, 0);
        report.Surfaces.Add(await CaptureWindowFrameAsync(
            run, window, name, null, null, loaded, clock.ElapsedMilliseconds, closed, left));
        report.Save(outputFolder);
    }

    // The window as a whole. The pixels DWM composed for it (WindowSnapshot) are
    // the truest, backdrop and caption buttons included; a window nobody can see
    // may deliver none, and then its XAML content is rendered instead, which the
    // technique field of the report says.
    public static async Task<SelfCheckSurface> CaptureWindowFrameAsync(
        InterfaceCaptureRun run,
        Window window,
        string name,
        string? page,
        string? label,
        bool loaded,
        long ms,
        int closed = 0,
        int left = 0)
    {
        string technique = "window-capture";
        string? file = null;
        int width = 0, height = 0;
        string? error = null;
        string? voided = null;
        if (loaded)
        {
            nint hwnd = WindowNative.GetWindowHandle(window);
            // In render mode no system capture is taken: the run reads no
            // system-composed pixel, so it does not depend on the system's
            // composition of a window nobody sees.
            if (!RenderOnly && await run.CaptureAsync(hwnd, name, page, label) && run.LastFile is { } captured)
            {
                file = Path.Combine("captures", captured);
                voided = await FindVoidAsync(Path.Combine(run.Directory, captured));
            }
            else
            {
                technique = "window-render";
                try
                {
                    string target = Path.Combine(run.Directory, page is null ? $"{name}.png" : $"{name}-{page}.png");
                    ElementImage.Result image = await ElementImage.CaptureWindowContentAsync(window, target);
                    file = Path.Combine("captures", Path.GetFileName(image.Files[0]));
                    width = image.Width;
                    height = image.Height;
                }
                catch (Exception ex)
                {
                    error = $"{ex.GetType().Name}: {ex.Message}";
                }
            }
        }
        return new SelfCheckSurface(name, page, label, loaded, ms, file, closed, left, technique, width, height, null, error, voided);
    }

    public const string Flag = "--capture";
    public const string RenderMode = "render";

    // True when the run was asked for `--capture render`: every window is then
    // taken by the framework's render alone. Set once by the executable before
    // its walk, from its arguments, so the many places that photograph a window
    // do not each carry the mode.
    public static bool RenderOnly { get; set; }

    // The value after --capture, or null when the flag is absent; as
    // SelfCheckTarget.ReadArgument reads --only.
    public static string? ReadArgument(string[] args)
    {
        int flag = Array.IndexOf(args, Flag);
        if (flag < 0) return null;
        return flag + 1 < args.Length ? args[flag + 1] : "";
    }

    // Reads the mode from the arguments; anything but "render" keeps the system capture.
    public static void UseArguments(string[] args)
        => RenderOnly = string.Equals(ReadArgument(args), RenderMode, StringComparison.OrdinalIgnoreCase);

    // Null when the capture can be true; else the sentence that voids the run.
    // The image is read back from the file the system wrote, because the
    // capture reports success whatever it holds (28 November: all white).
    internal static async Task<string?> FindVoidAsync(string path)
    {
        try
        {
            (byte[] pixels, int width, int height) = await ReadBgraAsync(path);
            CaptureFlatness.Result flat = CaptureFlatness.Measure(pixels, width, height);
            if (!flat.IsVoid) return null;
            return string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"the system's capture is one colour ({flat.Hex}) on {flat.Share * 100:0.00} % of its interior, a value that cannot be true");
        }
        catch (Exception ex)
        {
            return $"the system's capture could not be read back: {ex.GetType().Name}: {ex.Message}";
        }
    }

    // A PNG's pixels as BGRA8, not colour managed, with its size.
    public static async Task<(byte[] Pixels, int Width, int Height)> ReadBgraAsync(string path)
    {
        using var file = File.OpenRead(path);
        using Windows.Storage.Streams.IRandomAccessStream stream = file.AsRandomAccessStream();
        Windows.Graphics.Imaging.BitmapDecoder decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
        Windows.Graphics.Imaging.PixelDataProvider data = await decoder.GetPixelDataAsync(
            Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
            Windows.Graphics.Imaging.BitmapAlphaMode.Straight,
            new Windows.Graphics.Imaging.BitmapTransform(),
            Windows.Graphics.Imaging.ExifOrientationMode.IgnoreExifOrientation,
            Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage);
        return (data.DetachPixelData(), (int)decoder.PixelWidth, (int)decoder.PixelHeight);
    }

    // A capture shows the page alone. The walk itself leaves transient UI open:
    // in the compact rail, selecting a child of a group opens the group's
    // flyout, and it stays over the next pages (seen on the Diagnostics image).
    // Every popup open over the window is closed before its image is taken; the
    // count closed is recorded, and one that refuses to close is a failure of
    // that image, so a reviewer never judges a page hidden behind a popup.
    public static async Task<(int Closed, int StillOpen)> CloseTransientPopupsAsync(Window window)
    {
        if (window.Content?.XamlRoot is not { } root) return (0, 0);

        var open = VisualTreeHelper.GetOpenPopupsForXamlRoot(root);
        int closed = 0;
        foreach (Popup popup in open)
        {
            popup.IsOpen = false;
            closed++;
        }
        if (closed == 0) return (0, 0);

        // The close reaches the screen on the next frames.
        await Task.Delay(300);
        return (closed, VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count);
    }

    // The window's content reached Loaded, then two frames and a short settle,
    // as the page walk waits before a capture.
    public static async Task<bool> WaitUntilLoadedAsync(Window window)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (waited.Elapsed < TimeSpan.FromSeconds(5))
        {
            if (window.Content is FrameworkElement { IsLoaded: true })
            {
                await Task.Delay(600);
                return true;
            }
            await Task.Delay(30);
        }
        return false;
    }
}
