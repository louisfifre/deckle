namespace Deckle.Browser;

public static class FaviconCache
{
    public static string FileName(string host)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string name = new([.. host.Trim().ToLowerInvariant().Select(c => Array.IndexOf(invalid, c) >= 0 ? '_' : c)]);
        return (name.Length == 0 ? "_" : name) + ".png";
    }
}
