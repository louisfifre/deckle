using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Deckle.Folders.Views;

internal sealed class ShellFileIconProvider : IFileIconProvider, IDisposable
{
    private const long IconBudgetBytes = 4L * 1024 * 1024;
    private const long ThumbnailBudgetBytes = 48L * 1024 * 1024;

    private const long EmptyEntryBytes = 64;

    private readonly ShellWorkQueue _quick = new("Folders shell icons");
    private readonly ShellWorkQueue _extraction = new("Folders shell thumbnails");
    private readonly MemoryBoundedCache<FileIconKey, ImageSource?> _icons = new(IconBudgetBytes);
    private readonly MemoryBoundedCache<FileThumbnailKey, ImageSource?> _thumbnails = new(ThumbnailBudgetBytes);
    private readonly SemaphoreSlim _pdfRenders = new(2);

    public async Task<ImageSource?> GetAsync(string path, bool isFolder, int pixelSize, CancellationToken cancellation)
    {
        FileIconKey key = FileIconKey.For(path, isFolder, pixelSize);
        if (_icons.TryGet(key, out ImageSource? cached)) return cached;
        try
        {
            ShellImage? image = await _quick.RunAsync(() => ShellImageReader.ReadIcon(path, pixelSize), cancellation);
            ImageSource? source = image is null ? null : ToBitmap(image);
            _icons.Add(key, source, image?.Bytes ?? EmptyEntryBytes);
            return source;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    public async Task<ImageSource?> GetThumbnailAsync(string path, int pixelSize, CancellationToken cancellation)
    {
        try
        {
            FileThumbnailProbe? probe = await _quick.RunAsync(() => FileThumbnailProbe.Read(path), cancellation);
            if (probe is null) return null;

            FileThumbnailKey key = FileThumbnailKey.For(path, pixelSize, probe.LastWriteUtc);
            if (_thumbnails.TryGet(key, out ImageSource? cached)) return cached;

            ShellImage? image = await _quick.RunAsync(() => ShellImageReader.ReadCachedThumbnail(path, pixelSize), cancellation);
            if (image is null && probe.IsLocal)
            {
                image = PdfFirstPageReader.Previews(path)
                    ? await RenderPdfAsync(path, pixelSize, cancellation)
                    : await _extraction.RunAsync(() => ShellImageReader.ExtractThumbnail(path, pixelSize), cancellation);
            }

            ImageSource? source = image is null ? null : ToBitmap(image);
            _thumbnails.Add(key, source, image?.Bytes ?? EmptyEntryBytes);
            return source;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<ShellImage?> RenderPdfAsync(string path, int pixelSize, CancellationToken cancellation)
    {
        await _pdfRenders.WaitAsync(cancellation);
        try
        {
            return await Task.Run(() => PdfFirstPageReader.ReadAsync(path, pixelSize, cancellation), cancellation);
        }
        finally
        {
            _pdfRenders.Release();
        }
    }

    // Shell pixels are top-to-bottom and premultiplied, the layout WriteableBitmap.PixelBuffer holds, so copy them as they are.
    private static WriteableBitmap ToBitmap(ShellImage image)
    {
        var bitmap = new WriteableBitmap(image.Width, image.Height);
        image.Bgra.CopyTo(bitmap.PixelBuffer);
        bitmap.Invalidate();
        return bitmap;
    }

    public void Dispose()
    {
        _quick.Dispose();
        _extraction.Dispose();
    }
}
