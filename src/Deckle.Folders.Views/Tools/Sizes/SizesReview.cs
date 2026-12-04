using System.Runtime.CompilerServices;

namespace Deckle.Folders.Views;

// What the self-check drives in the sizes tool that the window's own review
// steps do not reach: an analysis held midway (12.23), its Stop button, and
// whether the report shown is whole. The window keeps its tool views to
// itself, so each sizes view registers here under the window that hosts it,
// as MapReview does; the tables hold them weakly.
public static class SizesReview
{
    private static readonly ConditionalWeakTable<IFoldersToolHost, SizesView> Views = new();
    private static readonly ConditionalWeakTable<IFoldersToolHost, SizeScanGate> Gates = new();

    internal static void Register(IFoldersToolHost host, SizesView view) => Views.AddOrUpdate(host, view);

    // The gate the next analyses in this window wait at, or null: in the app
    // nothing ever sets one.
    internal static SizeScanGate? GateFor(IFoldersToolHost host) => Gates.TryGetValue(host, out SizeScanGate? gate) ? gate : null;

    // From now on, the analyses in this window set aside the folders named,
    // until Release.
    public static SizeScanGate Hold(FoldersWindow window, Func<string, bool> folders)
    {
        var gate = new SizeScanGate(folders);
        Gates.AddOrUpdate(window, gate);
        return gate;
    }

    // Opens the gate and lets the next analyses run free.
    public static void Release(FoldersWindow window)
    {
        if (Gates.TryGetValue(window, out SizeScanGate? gate)) gate.Open();
        Gates.Remove(window);
    }

    // Waits until the running analysis has measured every folder the gate
    // does not hold, and the list has followed it.
    public static async Task WaitUntilHeldAsync(FoldersWindow window, TimeSpan patience)
    {
        if (!Views.TryGetValue(window, out SizesView? view) || GateFor(window) is not { } gate)
            throw new InvalidOperationException("No sizes analysis is held in this window.");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!(view.ProgressForReview is { ChildFolders: > 0 } p && gate.Held > 0
                 && p.ChildFoldersMeasured + gate.Held == p.ChildFolders))
        {
            if (clock.Elapsed > patience) throw new TimeoutException("The sizes analysis did not reach its held folders.");
            await Task.Delay(50);
        }
        // Two of the view's ticks, so the rows show what is measured.
        await Task.Delay(500);
    }

    // One plain click on the row of that path with Windows' click mode forced
    // to single, through the handler a click takes. False when the row is not
    // on screen.
    public static bool SingleClickRow(FoldersWindow window, string path)
    {
        if (!Views.TryGetValue(window, out SizesView? view)) return false;
        FilesView list = view.ListForReview;
        list.SingleClickForReview = true;
        try
        {
            return list.ClickItemForReview(System.IO.Path.GetFileName(path));
        }
        finally
        {
            list.SingleClickForReview = null;
        }
    }

    // Null when the list shows these names as rows, each its own (a loose file
    // as much as a folder), and no text of the list says the files are
    // gathered in one row. Otherwise what is wrong, for the step to fail with.
    public static string? CheckRowsForReview(FoldersWindow window, IReadOnlyList<string> names)
    {
        if (!Views.TryGetValue(window, out SizesView? view)) return "The sizes tool is not shown in this window.";
        FilesView list = view.ListForReview;
        IReadOnlyList<string> held = list.RowNamesForReview;
        string[] missing = [.. names.Where(n => !held.Contains(n, StringComparer.OrdinalIgnoreCase))];
        if (missing.Length > 0) return $"The sizes list has no row for {string.Join(", ", missing)}.";
        string? gathered = held.Concat(list.TextsForReview)
            .FirstOrDefault(t => t.Contains("Files in this folder", StringComparison.OrdinalIgnoreCase));
        return gathered is null ? null : $"The sizes list still gathers the files in one row: \"{gathered}\".";
    }

    // Null when the row of that name shows a size (not a grey shape) and a
    // share, both as text; otherwise what is wrong.
    public static string? CheckMeasuredRowForReview(FoldersWindow window, string name)
    {
        if (!Views.TryGetValue(window, out SizesView? view)) return "The sizes tool is not shown in this window.";
        return view.ListForReview.CheckMeasuredForReview(name);
    }

    // Null when the row shows its size as a value, as one the measure has
    // reached does while the rest runs; otherwise what is wrong.
    public static string? CheckMeasuredSizeForReview(FoldersWindow window, string name)
    {
        if (!Views.TryGetValue(window, out SizesView? view)) return "The sizes tool is not shown in this window.";
        return view.ListForReview.CheckSizeShownForReview(name);
    }

    // The row's size and share cells are grey shapes (name given), as a folder
    // the measure has not reached yet shows them; otherwise what is wrong.
    public static string? CheckPendingRowForReview(FoldersWindow window, string name)
    {
        if (!Views.TryGetValue(window, out SizesView? view)) return "The sizes tool is not shown in this window.";
        return view.ListForReview.CheckPendingForReview(name);
    }

    // The headings of the sizes list: Name, Size and Share, then the properties chosen.
    public static IReadOnlyList<string> HeadingsForReview(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ListForReview.HeadingsForReview : [];

    // The heaviest files the panel lists, each as (name, folder beneath it).
    public static IReadOnlyList<(string Name, string Where)> Heaviest(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.PanelForReview.HeaviestForReview : [];

    // The gesture on the heaviest file at that index. Throws when the panel
    // lists none there.
    public static void PickHeaviest(FoldersWindow window, int index)
    {
        if (!Views.TryGetValue(window, out SizesView? view) || !view.PanelForReview.PickHeaviestForReview(index))
            throw new InvalidOperationException($"The sizes panel lists no heaviest file at {index}.");
    }

    // The heaviest file the panel marks as picked, or null.
    public static string? MarkedHeaviest(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.PanelForReview.MarkedHeaviestForReview : null;

    // The names of the sizes list's rows, top to bottom.
    public static IReadOnlyList<string> RowNames(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ListForReview.RowNamesForReview : [];

    // Marks that file of the list as the menu's Keep, Delete and Clear mark
    // do. False when the list has no such row.
    public static bool Mark(FoldersWindow window, string name, FileMark mark) =>
        Views.TryGetValue(window, out SizesView? view) && view.ListForReview.MarkForReview(name, mark);

    // The Delete key on that one row of the sizes list, selected alone, through
    // the list's key handler: the row leaves the list and its file goes to the
    // Recycle Bin with no question. Throws when it does not.
    public static Task PressDeleteAsync(FoldersWindow window, string name) =>
        Views.TryGetValue(window, out SizesView? view)
            ? view.ListForReview.PressDeleteForReviewAsync(name)
            : throw new InvalidOperationException("The sizes tool is not shown in this window.");

    // The rows the sizes list has selected, by name.
    public static IReadOnlyList<string> SelectedNames(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ListForReview.SelectedNamesForReview : [];

    // The keys of the menu of that row (the "..." button's and the right
    // click's are the one menu), top to bottom; null when the row is absent.
    public static IReadOnlyList<string>? MenuKeys(FoldersWindow window, string name) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ListForReview.MenuKeysForReview(name) : null;

    // When the last analysis of the folder shown ended; null when none has.
    public static DateTimeOffset? LastRun(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.LastRunForReview : null;

    // Presses Stop, as a click does.
    public static void Stop(FoldersWindow window)
    {
        if (Views.TryGetValue(window, out SizesView? view)) view.StopForReview();
    }

    // The scan the view follows now, or null; two reads that return the same
    // object saw the same scan, not one started again.
    public static object? ScanOf(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ScanForReview : null;

    public static bool ShowsCompleteReport(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) && view.ShowsCompleteReportForReview;
}
