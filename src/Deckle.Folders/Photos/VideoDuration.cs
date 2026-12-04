using System.Globalization;
using Windows.Storage;

namespace Deckle.Folders;

// How long a video runs, read from the file's own header by Windows (the
// property system, the same figure Explorer shows), and the way the tile and
// the panel write it. The only file of the library that asks Windows for a
// video's properties.
public static class VideoDuration
{
    // Null when Windows cannot say: a file gone, locked, or in a container it
    // has no reader for. The tile then shows no length and the gallery goes
    // on. Privacy (spec, Behaviours): the event carries the extension and the
    // error type, never a name or a path.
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
        // A WinRT failure reaches .NET as a COMException, an IOException or a
        // plain Exception depending on its code, and none is the gallery's to
        // stop for.
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.VideoDurationReadFailed(Path.GetExtension(path).ToLowerInvariant(), ex.GetType().Name);
            return null;
        }
    }

    // "0:07", "12:34", "1:02:03": minutes and seconds, hours only when there
    // are some, as a player writes a length. Seconds are cut, not rounded, so
    // the tile never says a video runs longer than it does.
    public static string Text(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
        int hours = (int)duration.TotalHours;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{duration.Minutes:00}:{duration.Seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{duration.Minutes}:{duration.Seconds:00}");
    }
}
