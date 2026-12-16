using System.Runtime.CompilerServices;

namespace Deckle.Folders.Views;

public static class SizesReview
{
    private static readonly ConditionalWeakTable<IFoldersToolHost, SizesView> Views = new();
    private static readonly ConditionalWeakTable<IFoldersToolHost, SizeScanGate> Gates = new();

    internal static void Register(IFoldersToolHost host, SizesView view) => Views.AddOrUpdate(host, view);

    internal static SizeScanGate? GateFor(IFoldersToolHost host) => Gates.TryGetValue(host, out SizeScanGate? gate) ? gate : null;

    public static SizeScanGate Hold(FoldersWindow window, Func<string, bool> folders)
    {
        var gate = new SizeScanGate(folders);
        Gates.AddOrUpdate(window, gate);
        return gate;
    }

    public static void Release(FoldersWindow window)
    {
        if (Gates.TryGetValue(window, out SizeScanGate? gate)) gate.Open();
        Gates.Remove(window);
    }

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
        await Task.Delay(500);
    }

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

    public static string? CheckMeasuredRowForReview(FoldersWindow window, string name)
    {
        if (!Views.TryGetValue(window, out SizesView? view)) return "The sizes tool is not shown in this window.";
        return view.ListForReview.CheckMeasuredForReview(name);
    }

    public static string? CheckMeasuredSizeForReview(FoldersWindow window, string name)
    {
        if (!Views.TryGetValue(window, out SizesView? view)) return "The sizes tool is not shown in this window.";
        return view.ListForReview.CheckSizeShownForReview(name);
    }

    public static string? CheckPendingRowForReview(FoldersWindow window, string name)
    {
        if (!Views.TryGetValue(window, out SizesView? view)) return "The sizes tool is not shown in this window.";
        return view.ListForReview.CheckPendingForReview(name);
    }

    public static IReadOnlyList<string> HeadingsForReview(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ListForReview.HeadingsForReview : [];

    public static IReadOnlyList<(string Name, string Where)> Heaviest(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.PanelForReview.HeaviestForReview : [];

    public static void PickHeaviest(FoldersWindow window, int index)
    {
        if (!Views.TryGetValue(window, out SizesView? view) || !view.PanelForReview.PickHeaviestForReview(index))
            throw new InvalidOperationException($"The sizes panel lists no heaviest file at {index}.");
    }

    public static string? MarkedHeaviest(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.PanelForReview.MarkedHeaviestForReview : null;

    public static IReadOnlyList<string> RowNames(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ListForReview.RowNamesForReview : [];

    public static bool Mark(FoldersWindow window, string name, FileMark mark) =>
        Views.TryGetValue(window, out SizesView? view) && view.ListForReview.MarkForReview(name, mark);

    public static Task PressDeleteAsync(FoldersWindow window, string name) =>
        Views.TryGetValue(window, out SizesView? view)
            ? view.ListForReview.PressDeleteForReviewAsync(name)
            : throw new InvalidOperationException("The sizes tool is not shown in this window.");

    public static IReadOnlyList<string> SelectedNames(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ListForReview.SelectedNamesForReview : [];

    public static IReadOnlyList<string>? MenuKeys(FoldersWindow window, string name) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ListForReview.MenuKeysForReview(name) : null;

    public static DateTimeOffset? LastRun(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.LastRunForReview : null;

    public static void Stop(FoldersWindow window)
    {
        if (Views.TryGetValue(window, out SizesView? view)) view.StopForReview();
    }

    public static object? ScanOf(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) ? view.ScanForReview : null;

    public static bool ShowsCompleteReport(FoldersWindow window) =>
        Views.TryGetValue(window, out SizesView? view) && view.ShowsCompleteReportForReview;
}
