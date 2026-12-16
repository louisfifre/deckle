namespace Deckle.Folders;

public sealed record SongTags(string? Title, string? Artist, string? Album, int? Year, int? Track)
{
    public static SongTags None { get; } = new(null, null, null, null, null);

    public bool IsEmpty => Title is null && Artist is null && Album is null && Year is null && Track is null;

    internal static SongTags Of(string? title, string? artist, string? album, uint year, uint track) => new(
        title, artist, album,
        year <= int.MaxValue ? (int)year : null,
        track <= int.MaxValue ? (int)track : null);

    internal SongTags Normalised() => new(Text(Title), Text(Artist), Text(Album),
        Year is > 0 ? Year : null, Track is > 0 ? Track : null);

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
