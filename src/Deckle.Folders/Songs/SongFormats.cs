namespace Deckle.Folders;

// The audio files whose Details pane shows a Song group.
public static class SongFormats
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".m4a", ".wav", ".ogg", ".wma",
    };

    public static bool IsSong(string fileName) => Extensions.Contains(Path.GetExtension(fileName));
}
