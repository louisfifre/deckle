using System.Globalization;

namespace Deckle.Movies;

// A film summed up in the lines the list and the sheet show. Pure: the same
// description always gives the same text.
public static class FilmSummary
{
    // The title the file writes when it is not blank, else the file name
    // without its extension.
    public static string DisplayName(FilmEntry film)
    {
        string? title = film.Reading.Description?.Title;
        return string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(film.Path) : title;
    }

    // The form of File Explorer's Length column, hours unpadded: 1:58:23.
    // Null when the file wrote no duration or one that is no length of time.
    public static string? Duration(double? seconds)
    {
        if (seconds is not { } value || !double.IsFinite(value) || value < 0) return null;

        // Rounded to the nearest second, the way Explorer shows it.
        long total = (long)Math.Round(value, MidpointRounding.AwayFromZero);
        long hours = total / 3600;
        long minutes = total % 3600 / 60;
        long secs = total % 60;
        return string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{secs:00}");
    }

    // The picture's size from the first video track, "1920 × 1080" (U+00D7);
    // null when the file has none.
    public static string? ImageSize(FilmDescription film)
    {
        VideoSettings? video = film.Tracks.FirstOrDefault(t => t.Kind == FilmTrackKind.Video && t.Video is not null)?.Video;
        return video is null
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"{video.PixelWidth} × {video.PixelHeight}");
    }

    // The languages of the tracks of that kind in file order, each once, as the
    // format reads them (a track that writes none reads "eng"); empty when the
    // file has no such track.
    public static string TrackLanguages(FilmDescription film, FilmTrackKind kind) =>
        string.Join(", ", film.Tracks.Where(t => t.Kind == kind).Select(t => t.Language).Distinct(StringComparer.Ordinal));
}
