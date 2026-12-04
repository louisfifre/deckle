using System.Runtime.CompilerServices;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// What the self-check drives in the map that the window's own review steps
// do not reach: the "always read" box (12.8c), the boxes per kind, the file
// types of the bar's Filter, and the
// choice between flat and by sections (12.8a), which is the bar's Group. The window keeps its tool
// views to itself, so each map view registers here under the window that
// hosts it; the table holds them weakly, and a closed window takes its view.
public static class MapReview
{
    private static readonly ConditionalWeakTable<IFoldersToolHost, MapView> Views = new();

    internal static void Register(IFoldersToolHost host, MapView view) => Views.AddOrUpdate(host, view);

    // Ticks or unticks the box the way a click does, on the window's map
    // view; nothing happens before the map was first shown in that window.
    public static void SetAlwaysReadOnly(FoldersWindow window, bool alwaysReadOnly)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.SetAlwaysReadOnlyForReview(alwaysReadOnly);
    }

    // Ticks or unticks one kind's box the way a click does.
    public static void SetKindShown(FoldersWindow window, MapItemKind kind, bool shown)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.SetKindShownForReview(kind, shown);
    }

    // Ticks or unticks one file type in the bar's Filter, the way a click does.
    public static void SetFamilyShown(FoldersWindow window, MapFileFamily family, bool shown) =>
        window.ChooseFamilyForReview(family, shown);

    // Marks the file items of one path through the command the map's marks go
    // through (the bar's "Apply marks…" reads them); nothing happens before the
    // map was first shown in that window.
    public static void SetMark(FoldersWindow window, string path, Deckle.Folders.FileMark mark)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.SetMarksForReview(path, mark);
    }

    // How many rows the map's list holds now; 0 before the map was shown.
    public static int RowCount(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.RowCountForReview : 0;

    // One plain click on the selected row with Windows' click mode forced to
    // single, through the handler a click takes and through this launcher.
    // False when no row is selected or it is not on screen.
    public static bool SingleClickSelected(FoldersWindow window, Deckle.Folders.IFileLauncher launcher)
    {
        if (!Views.TryGetValue(window, out MapView? view)) return false;
        view.SingleClickForReview = true;
        try
        {
            return view.ClickSelectedForReview(launcher);
        }
        finally
        {
            view.SingleClickForReview = null;
        }
    }

    // Shows the rows by sections (12.8a) or flat (12.8b), the way a click on
    // the display's buttons does.
    public static void SetBySections(FoldersWindow window, bool bySections) =>
        window.ChooseGroupForReview(bySections ? FileGrouping.Type : FileGrouping.None);

    // The size of each row's file, top to bottom (null for an item with none);
    // empty before the map was shown.
    public static IReadOnlyList<long?> RowSizes(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.RowSizesForReview : [];

    // The name of each row, top to bottom.
    public static IReadOnlyList<string> RowNames(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.RowNamesForReview : [];

    // The titles of the sections of the panel now showing, top to bottom;
    // empty before the map was shown in that window.
    public static IReadOnlyList<string> DetailsSections(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.DetailsSectionsForReview() : [];

    // What is wrong with the order of the panel's sections (Header when the
    // item has one, then Measures, then Links), or null when it is right.
    public static string? DetailsOrderMismatch(FoldersWindow window)
    {
        IReadOnlyList<string> shown = DetailsSections(window);
        string header = FoldersText.Get("Map_Header_Section"), measures = FoldersText.Get("Map_Measures_Section"), links = FoldersText.Get("Map_Links_Section");
        string[] expected = [.. shown.Where(s => s == header), measures, .. shown.Where(s => s == links)];
        return shown.SequenceEqual(expected)
            ? null
            : $"The map's panel shows its sections as [{string.Join(", ", shown)}], not Header, Measures, Links in order.";
    }

    // Opens the selected item as a double-click or Enter does, through this
    // launcher instead of the window's own, so nothing leaves the app. False
    // when no row is selected.
    public static bool OpenSelected(FoldersWindow window, Deckle.Folders.IFileLauncher launcher) =>
        Views.TryGetValue(window, out MapView? view) && view.OpenSelectedForReview(launcher);
}
