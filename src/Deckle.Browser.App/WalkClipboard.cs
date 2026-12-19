namespace Deckle.Browser.App;

internal static class WalkClipboard
{
    public static string? Last { get; private set; }

    public static void Record(string text) => Last = text;

    public static void Clear() => Last = null;
}
