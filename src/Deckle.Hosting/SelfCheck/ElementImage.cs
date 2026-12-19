using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Deckle.Hosting.SelfCheck;

public static class ElementImage
{
    internal const int MaxPixels = 16384;

    private static readonly Windows.UI.Color LightSurface = Windows.UI.Color.FromArgb(255, 0xF9, 0xF9, 0xF9);
    private static readonly Windows.UI.Color DarkSurface = Windows.UI.Color.FromArgb(255, 0x2B, 0x2B, 0x2B);

    internal const int PageMargin = 32;

    public sealed record Result(IReadOnlyList<string> Files, int Width, int Height);

    public static async Task<Result> CapturePageAsync(FrameworkElement page, string basePath)
    {
        ScrollViewer? scroller = FindScroller(page);
        if (scroller?.Content is not FrameworkElement content)
        {
            (string single, int w, int h) = await RenderAsync(page, basePath + ".png");
            return new Result([single], w, h);
        }

        double scale = page.XamlRoot?.RasterizationScale ?? 1.0;
        double fullPixels = content.ActualHeight * scale;
        if (fullPixels <= MaxPixels)
        {
            (string single, int w, int h) = await RenderAsync(
                content, basePath + ".png", (int)Math.Round(PageMargin * scale));
            return new Result([single], w, h);
        }

        var files = new List<string>();
        double viewport = Math.Max(scroller.ViewportHeight, 1);
        double offset = 0;
        int width = 0, height = 0;
        for (int part = 1; offset < scroller.ExtentHeight; part++)
        {
            scroller.ChangeView(null, offset, null, disableAnimation: true);
            await NextFrameAsync();
            (string file, int w, int h) = await RenderAsync(scroller, $"{basePath}-{part}.png");
            files.Add(file);
            width = w;
            height += h;
            offset += viewport;
        }
        scroller.ChangeView(null, 0, null, disableAnimation: true);
        return new Result(files, width, height);
    }

    public static async Task<Result> CaptureWindowContentAsync(Window window, string path)
    {
        if (window.Content is not FrameworkElement root)
            throw new InvalidOperationException("The window has no content to render.");
        (string file, int w, int h) = await RenderAsync(root, path);
        return new Result([file], w, h);
    }

    private static async Task<(string Path, int Width, int Height)> RenderAsync(
        FrameworkElement element, string path, int margin = 0)
    {
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(element);
        int width = bitmap.PixelWidth;
        int height = bitmap.PixelHeight;
        if (width == 0 || height == 0)
            throw new InvalidOperationException("The element rendered to an empty image.");

        IBuffer pixels = await bitmap.GetPixelsAsync();
        byte[] bgra = new byte[pixels.Length];
        Windows.Storage.Streams.DataReader.FromBuffer(pixels).ReadBytes(bgra);

        Windows.UI.Color surface = element.ActualTheme == ElementTheme.Dark ? DarkSurface : LightSurface;
        FlattenOnto(bgra, surface);
        if (margin > 0)
        {
            bgra = Pad(bgra, width, height, margin, surface);
            width += 2 * margin;
            height += 2 * margin;
        }

        using var stream = new InMemoryRandomAccessStream();
        BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
            (uint)width, (uint)height, 96, 96, bgra);
        await encoder.FlushAsync();

        stream.Seek(0);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (FileStream file = File.Create(path))
            await stream.AsStreamForRead().CopyToAsync(file);
        return (path, width, height);
    }

    internal static void FlattenOnto(byte[] bgra, Windows.UI.Color surface)
    {
        for (int i = 0; i + 3 < bgra.Length; i += 4)
        {
            int inverse = 255 - bgra[i + 3];
            bgra[i] = (byte)Math.Min(255, bgra[i] + surface.B * inverse / 255);
            bgra[i + 1] = (byte)Math.Min(255, bgra[i + 1] + surface.G * inverse / 255);
            bgra[i + 2] = (byte)Math.Min(255, bgra[i + 2] + surface.R * inverse / 255);
            bgra[i + 3] = 255;
        }
    }

    internal static byte[] Pad(byte[] bgra, int width, int height, int margin, Windows.UI.Color surface)
    {
        int paddedWidth = width + 2 * margin;
        byte[] padded = new byte[paddedWidth * (height + 2 * margin) * 4];
        for (int i = 0; i < padded.Length; i += 4)
        {
            padded[i] = surface.B;
            padded[i + 1] = surface.G;
            padded[i + 2] = surface.R;
            padded[i + 3] = 255;
        }
        for (int row = 0; row < height; row++)
            System.Buffer.BlockCopy(bgra, row * width * 4, padded, ((row + margin) * paddedWidth + margin) * 4, width * 4);
        return padded;
    }

    internal static ScrollViewer? FindScroller(DependencyObject root)
    {
        ScrollViewer? best = null;
        void Walk(DependencyObject node)
        {
            if (node is ScrollViewer sv && (best is null || sv.ViewportHeight > best.ViewportHeight))
                best = sv;
            int count = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
                Walk(VisualTreeHelper.GetChild(node, i));
        }
        Walk(root);
        return best;
    }

    private static Task NextFrameAsync()
    {
        var rendered = new TaskCompletionSource();
        void OnRendering(object? sender, object e)
        {
            CompositionTarget.Rendering -= OnRendering;
            rendered.TrySetResult();
        }
        CompositionTarget.Rendering += OnRendering;
        return Task.WhenAny(rendered.Task, Task.Delay(1000));
    }
}
