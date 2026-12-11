namespace Deckle.Folders.Views;

internal static class PhotoText
{
    private const int NamesShown = 5;

    public static string Count(string key, int count) =>
        FoldersText.Format(count <= 1 ? key + "_One" : key + "_Other", count);

    public static string Names(IReadOnlyList<string> names)
    {
        string shown = string.Join(", ", names.Take(NamesShown));
        int more = names.Count - NamesShown;
        return more <= 0 ? shown : FoldersText.Format("Photos_NamesMore_Format", shown, more);
    }
}
