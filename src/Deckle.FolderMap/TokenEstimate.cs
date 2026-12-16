namespace Deckle.FolderMap;

public static class TokenEstimate
{
    public const int CharactersPerToken = 4;

    public static int Of(string text) => (text.Length + CharactersPerToken - 1) / CharactersPerToken;
}

internal static class TextLines
{
    public static int Count(string text)
    {
        if (text.Length == 0) return 0;
        int lines = text.AsSpan().Count('\n');
        return text[^1] == '\n' ? lines : lines + 1;
    }

    public static string[] Split(string text) => text.Replace("\r\n", "\n").Split('\n');

    public static int At(string text, int index) => text.AsSpan(0, index).Count('\n') + 1;
}
