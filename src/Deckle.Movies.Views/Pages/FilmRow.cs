namespace Deckle.Movies.Views;

// One film of the list as its row draws it. Built in code from the entry and
// its summary, so the row's template binds to plain properties (x:Bind), never
// by reflection.
internal sealed class FilmRow
{
    // Segoe Fluent Icons code points: Video, and Warning for a film the core refused.
    private const string FilmGlyph = "";
    private const string UnreadableGlyph = "";

    private const string Separator = " · ";

    private FilmRow(FilmEntry film, string name, string glyph, string detail)
    {
        Film = film;
        Name = name;
        Glyph = glyph;
        Detail = detail;
    }

    public FilmEntry Film { get; }
    public string Name { get; }
    public string Glyph { get; }

    // The second line: what the file declares, or why it cannot be read.
    public string Detail { get; }

    // A screen reader says the row as a sighted person reads it.
    public string AccessibleName => Detail.Length == 0 ? Name : MoviesText.Format("Row_Accessible_Format", Name, Detail);

    public static FilmRow From(FilmEntry film)
    {
        string name = FilmSummary.DisplayName(film);
        if (film.Reading.Description is not { } description)
        {
            // Exactly one of Description and Failure is set.
            FilmReadFailureKind kind = film.Reading.Failure?.Kind ?? FilmReadFailureKind.CoreFailed;
            return new FilmRow(film, name, UnreadableGlyph, FilmFailureText.Of(kind));
        }

        var parts = new List<string>();
        if (FilmSummary.Duration(description.DurationSeconds) is { } duration) parts.Add(duration);
        if (FilmSummary.ImageSize(description) is { } size) parts.Add(size);
        string audio = FilmSummary.TrackLanguages(description, FilmTrackKind.Audio);
        if (audio.Length > 0) parts.Add(MoviesText.Format("Row_Audio_Format", audio));
        string subtitles = FilmSummary.TrackLanguages(description, FilmTrackKind.Subtitle);
        if (subtitles.Length > 0) parts.Add(MoviesText.Format("Row_Subtitles_Format", subtitles));
        return new FilmRow(film, name, FilmGlyph, string.Join(Separator, parts));
    }
}
