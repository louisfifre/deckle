using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;

namespace Deckle.Paste.Views;

public sealed partial class PasteWindow
{
    private const double ThumbnailDip = 28;

    private static async Task<SoftwareBitmap?> DecodeThumbnailAsync(BitmapDecoder decoder, double rasterizationScale)
    {
        try
        {
            uint width = decoder.PixelWidth, height = decoder.PixelHeight;
            double target = Math.Ceiling(ThumbnailDip * rasterizationScale);
            double factor = Math.Min(1.0, target / Math.Max(1, Math.Min(width, height)));
            var transform = new BitmapTransform
            {
                ScaledWidth = (uint)Math.Max(1, Math.Round(width * factor)),
                ScaledHeight = (uint)Math.Max(1, Math.Round(height * factor)),
                InterpolationMode = BitmapInterpolationMode.Fant,
            };
            return await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        }
        catch (Exception ex)
        {
            PasteWindowLog.ThumbnailFailed(ex);
            return null;
        }
    }

    private static async Task<ImageSource?> ToImageSourceAsync(SoftwareBitmap? thumbnail)
    {
        if (thumbnail is null) return null;
        try
        {
            var source = new SoftwareBitmapSource();
            await source.SetBitmapAsync(thumbnail);
            return source;
        }
        catch (Exception ex)
        {
            PasteWindowLog.ThumbnailFailed(ex);
            return null;
        }
        finally
        {
            thumbnail.Dispose();
        }
    }
}
