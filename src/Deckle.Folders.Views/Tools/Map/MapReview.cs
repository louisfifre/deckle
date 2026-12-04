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

    // The readings of this window wait at a gate until Release, or until Stop
    // is pressed: the person has the time to see a reading go on. In the app
    // nothing ever holds one.
    private static readonly ConditionalWeakTable<IFoldersToolHost, ManualResetEventSlim> Holds = new();

    public static void HoldReading(FoldersWindow window) => Holds.AddOrUpdate(window, new ManualResetEventSlim(false));

    public static void ReleaseReading(FoldersWindow window)
    {
        if (!Holds.TryGetValue(window, out ManualResetEventSlim? gate)) return;
        gate.Set();
        Holds.Remove(window);
    }

    // Called from the reading's thread: waits at the gate, if one holds, and
    // goes on once it opens or the person stops the reading.
    internal static void WaitIfHeld(IFoldersToolHost host, CancellationToken stop)
    {
        if (!Holds.TryGetValue(host, out ManualResetEventSlim? gate)) return;
        try
        {
            gate.Wait(stop);
        }
        catch (OperationCanceledException)
        {
        }
    }

    // Whether the reading's line shows with its Stop button, and what it says.
    public static bool ReadingShown(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) && view.ReadingShownForReview;

    // Whether the grey list shapes stand where the rows will be, with no row up.
    public static bool ReadingShapesShown(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) && view.ReadingShapesShownForReview && !view.RowsShownForReview;

    public static string ReadingText(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.ReadingTextForReview : "";

    // Presses the reading's Stop button, as a click does.
    public static void StopReading(FoldersWindow window)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.StopForReview();
    }

    // The bar that says the reading was stopped, and its message; null when it is not open.
    public static string? StoppedMessage(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) && view.StoppedShownForReview ? view.StoppedMessageForReview : null;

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

    // Several rows selected as Ctrl+click on each does, then the panel of the
    // group; the names selected afterwards. Throws when a row is not in the list.
    public static IReadOnlyList<string> SelectRows(FoldersWindow window, params string[] names)
    {
        if (!Views.TryGetValue(window, out MapView? view) || !view.SelectForReview(names))
            throw new InvalidOperationException($"One of {string.Join(", ", names)} is not in the map's list.");
        return view.SelectedNamesForReview;
    }

    public static IReadOnlyList<string> SelectedNames(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.SelectedNamesForReview : [];

    // A click on the empty part of the map's list, which clears the selection.
    public static bool TapEmpty(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) && view.TapEmptyForReview();

    // The sections of the list as grouped now: title and row count.
    public static IReadOnlyList<(string Title, int Count)> Sections(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.SectionsForReview : [];

    // Groups the map's list by a Labels property (by name: Tags, or one of the
    // person's own) through the handler the Group menu's item calls, and
    // requires the Group menu to offer it. Returns the sections: title and rows.
    public static async Task<IReadOnlyList<(string Title, int Count)>> GroupByPropertyAsync(FoldersWindow window, string property)
    {
        if (!window.GroupPropertiesForReview.Contains(property))
            throw new InvalidOperationException($"The Group menu does not offer {property}.");
        string id = FoldersToolCatalog.ItemProperties.LabelsProperties().FirstOrDefault(p => p.Name == property)?.Id
            ?? throw new InvalidOperationException($"There is no Labels property named {property}.");
        window.ChooseGroupPropertyForReview(id);
        await Task.Delay(300);
        return Sections(window);
    }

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

    // The value the panel shows for the row of that label (its words, not its
    // key) and the tooltip on it; null when the panel has no such row.
    public static (string Text, string? ToolTip)? DetailsValue(FoldersWindow window, string label) =>
        Views.TryGetValue(window, out MapView? view) ? view.DetailsValueForReview(label) : null;

    // The label of the panel's "Read" row, as the panel words it.
    public static string ReadLabel => FoldersText.Get("Map_Details_Loading");

    // What is wrong with the order of the panel's sections (Header when the
    // item has one, then Measures, then Properties when it has a value, then Links), or null when it is right.
    public static string? DetailsOrderMismatch(FoldersWindow window)
    {
        IReadOnlyList<string> shown = DetailsSections(window);
        string header = FoldersText.Get("Map_Header_Section"), measures = FoldersText.Get("Map_Measures_Section"), links = FoldersText.Get("Map_Links_Section");
        string properties = FoldersText.Get("Properties_Section");
        string[] expected = [.. shown.Where(s => s == header), measures, .. shown.Where(s => s == properties), .. shown.Where(s => s == links)];
        return shown.SequenceEqual(expected)
            ? null
            : $"The map's panel shows its sections as [{string.Join(", ", shown)}], not Header, Measures, Properties, Links in order.";
    }

    // Opens the selected item as a double-click or Enter does, through this
    // launcher instead of the window's own, so nothing leaves the app. False
    // when no row is selected.
    public static bool OpenSelected(FoldersWindow window, Deckle.Folders.IFileLauncher launcher) =>
        Views.TryGetValue(window, out MapView? view) && view.OpenSelectedForReview(launcher);

    // The keys of the menu a right click on that row of the list asks for, top
    // to bottom; null when the map has no such row.
    public static IReadOnlyList<string>? MenuKeys(FoldersWindow window, string name) =>
        Views.TryGetValue(window, out MapView? view) ? view.MenuKeysForReview(name) : null;

    // Presses the button of three dots of that row, which shows its menu; the
    // keys it holds, or null when the row is not on screen. Close it with HideMenu.
    public static IReadOnlyList<string>? ShowRowMenu(FoldersWindow window, string name) =>
        Views.TryGetValue(window, out MapView? view) ? view.ShowRowMenuForReview(name) : null;

    public static void HideMenu(FoldersWindow window)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.HideMenuForReview();
    }

    // Runs the entry of that key of the row's menu as a click on it does (the
    // keys are those of MenuKeys). False when the row or the entry is absent.
    public static bool InvokeMenu(FoldersWindow window, string name, string key) =>
        Views.TryGetValue(window, out MapView? view) && view.InvokeMenuForReview(name, key);

    // The keys of the menu a right click on a node of the panel's graph asks
    // for (the middle node's when no name is given); null when the panel shows
    // no graph or no node bears the name.
    public static IReadOnlyList<string>? GraphMenuKeys(FoldersWindow window, string? name = null) =>
        Views.TryGetValue(window, out MapView? view) ? view.GraphMenuKeysForReview(name) : null;

    // The pointer over the node of that name in the panel's graph (the middle
    // one when no name is given), then away from it: each node's opacity
    // while it is over, and once it has left. Null when the panel shows no
    // graph or no node bears the name.
    public static (IReadOnlyList<(string Name, double Opacity)> Over, IReadOnlyList<(string Name, double Opacity)> Away)? GraphHover(
        FoldersWindow window, string? name = null) =>
        Views.TryGetValue(window, out MapView? view) ? view.GraphHoverForReview(name) : null;

    // The tooltip of each link's line in the panel's graph, and the lines of
    // the panel's lists with their type beside the name (dictation D58).
    public static IReadOnlyList<(string Name, string? ToolTip)>? GraphLineTips(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.GraphLineTipsForReview() : null;

    // The three words a link's way is said in: cites, cited by, both ways.
    public static IReadOnlyList<string> LinkWays =>
    [
        FoldersText.Get("Map_LinkType_Cites"), FoldersText.Get("Map_LinkType_CitedBy"), FoldersText.Get("Map_LinkType_Both")];

    public static IReadOnlyList<string> LinkListLines(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.LinkListLinesForReview() : [];

    // Null when the row shows the word of the mark beside its sign (none for
    // no mark); otherwise what is wrong.
    public static string? CheckMarkWord(FoldersWindow window, string name, Deckle.Folders.FileMark mark) =>
        Views.TryGetValue(window, out MapView? view) ? view.CheckMarkWordForReview(name, mark) : "The map was not shown in this window.";
}
