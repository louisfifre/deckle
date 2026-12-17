using System.Globalization;
using Deckle.Diagnostics;
using Windows.Storage;

namespace Deckle.Folders;

public static class VideoDuration
{
    public static async Task<TimeSpan?> ReadAsync(string path, CancellationToken cancellation)
    {
        try
        {
            cancellation.ThrowIfCancellationRequested();
            StorageFile file = await StorageFile.GetFileFromPathAsync(path).AsTask(cancellation);
            cancellation.ThrowIfCancellationRequested();
            var properties = await file.Properties.GetVideoPropertiesAsync().AsTask(cancellation);
            return properties.Duration > TimeSpan.Zero ? properties.Duration : null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.VideoDurationReadFailed(Path.GetExtension(path).ToLowerInvariant(), ExceptionTypeName.Of(ex));
            return null;
        }
    }

    public static string Text(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
        int hours = (int)duration.TotalHours;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{duration.Minutes:00}:{duration.Seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{duration.Minutes}:{duration.Seconds:00}");
    }
}
