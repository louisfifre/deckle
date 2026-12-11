using System.Runtime.CompilerServices;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

public static class MapReview
{
    private static readonly ConditionalWeakTable<IFoldersToolHost, MapView> Views = new();

    internal static void Register(IFoldersToolHost host, MapView view) => Views.AddOrUpdate(host, view);

    private static readonly ConditionalWeakTable<IFoldersToolHost, ManualResetEventSlim> Holds = new();

    public static void HoldReading(FoldersWindow window) => Holds.AddOrUpdate(window, new ManualResetEventSlim(false));

    public static void ReleaseReading(FoldersWindow window)
    {
        if (!Holds.TryGetValue(window, out ManualResetEventSlim? gate)) return;
        gate.Set();
        Holds.Remove(window);
    }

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

    public static bool ReadingShown(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) && view.ReadingShownForReview;

    public static bool ReadingShapesShown(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) && view.ReadingShapesShownForReview && !view.RowsShownForReview;

    public static string ReadingText(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.ReadingTextForReview : "";

    public static void StopReading(FoldersWindow window)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.StopForReview();
    }

    public static string? StoppedMessage(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) && view.StoppedShownForReview ? view.StoppedMessageForReview : null;

    public static void SetAlwaysReadOnly(FoldersWindow window, bool alwaysReadOnly)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.SetAlwaysReadOnlyForReview(alwaysReadOnly);
    }

    public static void SetKindShown(FoldersWindow window, MapItemKind kind, bool shown)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.SetKindShownForReview(kind, shown);
    }

    public static void SetFamilyShown(FoldersWindow window, MapFileFamily family, bool shown) =>
        window.ChooseFamilyForReview(family, shown);

    public static void SetMark(FoldersWindow window, string path, Deckle.Folders.FileMark mark)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.SetMarksForReview(path, mark);
    }

    public static int RowCount(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.RowCountForReview : 0;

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

    public static void SetBySections(FoldersWindow window, bool bySections) =>
        window.ChooseGroupForReview(bySections ? FileGrouping.Type : FileGrouping.None);

    public static IReadOnlyList<string> SelectRows(FoldersWindow window, params string[] names)
    {
        if (!Views.TryGetValue(window, out MapView? view) || !view.SelectForReview(names))
            throw new InvalidOperationException($"One of {string.Join(", ", names)} is not in the map's list.");
        return view.SelectedNamesForReview;
    }

    public static IReadOnlyList<string> SelectedNames(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.SelectedNamesForReview : [];

    public static bool TapEmpty(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) && view.TapEmptyForReview();

    public static IReadOnlyList<(string Title, int Count)> Sections(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.SectionsForReview : [];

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

    public static IReadOnlyList<long?> RowSizes(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.RowSizesForReview : [];

    public static IReadOnlyList<string> RowNames(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.RowNamesForReview : [];

    public static IReadOnlyList<string> DetailsSections(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.DetailsSectionsForReview() : [];

    public static (string Text, string? ToolTip)? DetailsValue(FoldersWindow window, string label) =>
        Views.TryGetValue(window, out MapView? view) ? view.DetailsValueForReview(label) : null;

    public static string ReadLabel => FoldersText.Get("Map_Details_Loading");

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

    public static bool OpenSelected(FoldersWindow window, Deckle.Folders.IFileLauncher launcher) =>
        Views.TryGetValue(window, out MapView? view) && view.OpenSelectedForReview(launcher);

    public static IReadOnlyList<string>? MenuKeys(FoldersWindow window, string name) =>
        Views.TryGetValue(window, out MapView? view) ? view.MenuKeysForReview(name) : null;

    public static IReadOnlyList<string>? ShowRowMenu(FoldersWindow window, string name) =>
        Views.TryGetValue(window, out MapView? view) ? view.ShowRowMenuForReview(name) : null;

    public static void HideMenu(FoldersWindow window)
    {
        if (Views.TryGetValue(window, out MapView? view)) view.HideMenuForReview();
    }

    public static bool InvokeMenu(FoldersWindow window, string name, string key) =>
        Views.TryGetValue(window, out MapView? view) && view.InvokeMenuForReview(name, key);

    public static IReadOnlyList<string>? GraphMenuKeys(FoldersWindow window, string? name = null) =>
        Views.TryGetValue(window, out MapView? view) ? view.GraphMenuKeysForReview(name) : null;

    public static (IReadOnlyList<(string Name, double Opacity)> Over, IReadOnlyList<(string Name, double Opacity)> Away)? GraphHover(
        FoldersWindow window, string? name = null) =>
        Views.TryGetValue(window, out MapView? view) ? view.GraphHoverForReview(name) : null;

    public static IReadOnlyList<(string Name, string? ToolTip)>? GraphLineTips(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.GraphLineTipsForReview() : null;

    public static IReadOnlyList<string> LinkWays =>
    [
        FoldersText.Get("Map_LinkType_Cites"), FoldersText.Get("Map_LinkType_CitedBy"), FoldersText.Get("Map_LinkType_Both")];

    public static IReadOnlyList<string> LinkListLines(FoldersWindow window) =>
        Views.TryGetValue(window, out MapView? view) ? view.LinkListLinesForReview() : [];

    public static string? CheckMarkWord(FoldersWindow window, string name, Deckle.Folders.FileMark mark) =>
        Views.TryGetValue(window, out MapView? view) ? view.CheckMarkWordForReview(name, mark) : "The map was not shown in this window.";
}
