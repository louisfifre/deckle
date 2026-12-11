using System.Globalization;

namespace Deckle.Movies;

public static class FilmSummary
{
    public static string DisplayName(FilmEntry film)
    {
        string? title = film.Reading.Description?.Title;
        return string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(film.Path) : title;
    }

    public static string? Duration(double? seconds)
    {
        if (seconds is not { } value || !double.IsFinite(value) || value < 0) return null;

        long total = (long)Math.Round(value, MidpointRounding.AwayFromZero);
        long hours = total / 3600;
        long minutes = total % 3600 / 60;
        long secs = total % 60;
        return string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{secs:00}");
    }

    public static string? ImageSize(FilmDescription film)
    {
        VideoSettings? video = film.Tracks.FirstOrDefault(t => t.Kind == FilmTrackKind.Video && t.Video is not null)?.Video;
        return video is null
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"{video.PixelWidth} × {video.PixelHeight}");
    }

    public static string TrackLanguages(FilmDescription film, FilmTrackKind kind) =>
        string.Join(", ", film.Tracks.Where(t => t.Kind == kind).Select(t => t.Language).Distinct(StringComparer.Ordinal));
}
