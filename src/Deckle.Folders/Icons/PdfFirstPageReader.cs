using Deckle.Diagnostics;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Deckle.Folders;

public static class PdfFirstPageReader
{
    private const int WrongPasswordHResult = unchecked((int)0x8007052B);

    public static bool Previews(string path) =>
        string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase);

    public static async Task<ShellImage?> ReadAsync(string path, int pixelSize, CancellationToken cancellation)
    {
        if (pixelSize <= 0) return null;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            StorageFile file = await StorageFile.GetFileFromPathAsync(path).AsTask(cancellation);
            cancellation.ThrowIfCancellationRequested();
            PdfDocument document = await PdfDocument.LoadFromFileAsync(file).AsTask(cancellation);
            if (document.PageCount == 0) return null;
            cancellation.ThrowIfCancellationRequested();

            using PdfPage page = document.GetPage(0);
            (uint width, uint height) = Fit(page.Size.Width, page.Size.Height, pixelSize);
            var options = new PdfPageRenderOptions
            {
                DestinationWidth = width,
                DestinationHeight = height,
                BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255),
            };
            using var stream = new InMemoryRandomAccessStream();
            await page.RenderToStreamAsync(stream, options).AsTask(cancellation);

            cancellation.ThrowIfCancellationRequested();
            BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream).AsTask(cancellation);
            var transform = new BitmapTransform
            {
                ScaledWidth = width,
                ScaledHeight = height,
                InterpolationMode = BitmapInterpolationMode.Fant,
            };
            PixelDataProvider pixels = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage).AsTask(cancellation);
            return new ShellImage((int)width, (int)height, pixels.DetachPixelData());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            string reason = ex.HResult == WrongPasswordHResult ? "protected" : "unreadable";
            DeckleFoldersSource.Log.PreviewNotDrawn("pdf", reason, ExceptionTypeName.Of(ex), ex.HResult);
            return null;
        }
    }

    internal static (uint Width, uint Height) Fit(double pageWidth, double pageHeight, int pixelSize)
    {
        if (pageWidth <= 0 || pageHeight <= 0) return ((uint)pixelSize, (uint)pixelSize);
        double scale = pixelSize / Math.Max(pageWidth, pageHeight);
        return ((uint)Math.Max(1, Math.Round(pageWidth * scale)), (uint)Math.Max(1, Math.Round(pageHeight * scale)));
    }
}
