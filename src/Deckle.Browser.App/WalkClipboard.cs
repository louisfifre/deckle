namespace Deckle.Browser.App;

// The self-check never writes the user's clipboard: the browser window's CopyText
// seam is set to Record, and a walk reads what the window would have copied.
internal static class WalkClipboard
{
    public static string? Last { get; private set; }

    public static void Record(string text) => Last = text;

    public static void Clear() => Last = null;
}
