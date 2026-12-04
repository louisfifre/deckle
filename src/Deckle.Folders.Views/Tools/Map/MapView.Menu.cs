using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Deckle.Core;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// The menu of an item of the map (spec, "Moving among folders" 10 and "Looking
// at files" 6, "Marking files to keep or delete"): the file tool's one menu
// (ItemMenu), from the right click and the menu key on a row of the list, from
// the button of three dots at the row's right edge, and from a right click on
// a file's node in the graph, so the four cannot differ.
//
// A file item has every entry the file tool's menu has for a file: Open, Show
// in File Explorer, Move to the Recycle Bin, Keep, Delete and Clear mark (only
// when the file carries a mark). Rename by date is for photos, and the map
// lists none. A server is a few lines of a configuration file shared with other
// items, not a file of its own: it takes no mark and is never sent to the bin
// from here (that would remove the file that declares the others too), so its
// menu holds Open and Show in File Explorer, which act on the configuration
// file that declares it.
//
// A mark goes through SetMarks, to the folder's shared store, so the file tool
// and the photo tool show it too and the bar's "Apply marks…" follows at once.
internal sealed partial class MapView
{
    private readonly IRecycleBin _bin;

    // The menu last shown, so the self-check can close it.
    private MenuFlyout? _shownMenu;

    private void OnRowMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: MapRow row } anchor) ShowMenu(BuildMenu(row), anchor);
    }

    // Right click, menu key, Shift+F10 and press and hold all come here. A
    // pointer gives its position; the keyboard does not, and the menu opens on
    // the focused row.
    private void OnRowsContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is not MapRow row) return;
        MenuFlyout menu = BuildMenu(row);
        if (e.TryGetPosition(sender, out Windows.Foundation.Point position))
        {
            _shownMenu = menu;
            menu.ShowAt((FrameworkElement)sender, new FlyoutShowOptions { Position = position });
        }
        else if (Rows.ContainerFromItem(row) is FrameworkElement container)
            ShowMenu(menu, container);
        else
            ShowMenu(menu, (FrameworkElement)sender);
        e.Handled = true;
    }

    private void ShowMenu(MenuFlyout menu, FrameworkElement anchor)
    {
        _shownMenu = menu;
        // The self-check's window stands off every monitor, and a menu left
        // free to leave the window is brought back onto one, where the run's
        // guard sees it: shown for the review, it stays in the window, as the
        // window's own review menus do (FoldersWindow.ShowReviewMenu).
        if (_menuInWindowForReview) menu.ShouldConstrainToRootBounds = true;
        _menuInWindowForReview = false;
        menu.ShowAt(anchor);
    }

    private bool _menuInWindowForReview;

    // The row asked on is selected first, as the file tool does, so the menu
    // never acts on what the person cannot see chosen.
    internal MenuFlyout BuildMenu(MapRow row)
    {
        if (!SelectedRows().Any(r => r.Item.Id == row.Item.Id)) Rows.SelectedItem = row;
        return BuildMenu(row.Item, [.. SelectedRows().Select(r => r.Item)]);
    }

    // The menu of an item wherever it is asked: a row, or a node of the graph,
    // which does not change the selection. Open, Show in File Explorer and the
    // bin act on the item asked on; a mark goes to every item selected, as in
    // the file tool.
    internal MenuFlyout BuildMenu(MapItem item) => BuildMenu(item, [item]);

    private MenuFlyout BuildMenu(MapItem item, IReadOnlyList<MapItem> marked)
    {
        bool file = item.Kind != MapItemKind.McpServer;
        return ItemMenu.Build(new ItemMenuCommands(
            IsFile: file,
            CanClear: marked.Any(i => i.Kind != MapItemKind.McpServer && MarkOf(i) != FileMark.None),
            Open: () => _ = OpenAsync(item),
            ShowInFolder: () => _ = ShowInFolderAsync(item),
            Recycle: file ? () => _ = RecycleAsync(item) : null,
            Mark: mark => SetMarks(marked, mark)));
    }

    private MenuFlyout? BuildGraphMenu(MapItem item)
    {
        MenuFlyout menu = BuildMenu(item);
        _shownMenu = menu;
        return menu;
    }

    private async Task ShowInFolderAsync(MapItem item)
    {
        Notice.IsOpen = false;
        string path = item.Path;
        LaunchOutcome outcome = await Task.Run(() => _launcher.ShowInFolder(path));
        string? message = outcome.Status switch
        {
            LaunchStatus.Missing => FoldersText.Format("Files_Gone_Format", item.Name),
            LaunchStatus.Failed => FoldersText.Format("Files_ShowInFolder_Failed_Format", item.Name),
            _ => null,
        };
        if (message is null) return;
        Notice.Message = message;
        Notice.IsOpen = true;
    }

    // One file to the Recycle Bin, as the file tool's menu sends one item,
    // with no question first. The folder is read again once it has left, so
    // every item of that file goes from the list and the graph; a file Windows
    // kept stays, and the bar says so.
    private async Task RecycleAsync(MapItem item)
    {
        if (_host.ApplyingMarks || _place is not { } place) return;
        string path = item.Path;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        RecycleOutcome outcome = await Task.Run(() => _bin.RecycleItem(path));
        bool stayed = outcome.Status is RecycleStatus.Refused or RecycleStatus.Failed or RecycleStatus.NotDone;
        bool destroyed = outcome.Status == RecycleStatus.DeletedForGood;
        DeckleFoldersSource.Log.ItemsRecycled(
            1, outcome.Status == RecycleStatus.Recycled ? 1 : 0, stayed ? 1 : 0, destroyed ? 1 : 0, clock.ElapsedMilliseconds);

        if (outcome.LeftItsFolder)
        {
            string? keep = _selection is { } selected && !Matches(_map!, item, selected) ? selected : null;
            await ShowAsync(place, keep, CancellationToken.None);
        }
        if (destroyed) Tell(InfoBarSeverity.Error, FoldersText.Format("Files_Recycle_Destroyed_Format", item.Name));
        else if (stayed) Tell(InfoBarSeverity.Warning, FoldersText.Format("Files_Recycle_Stayed_Format", item.Name));
        else if (outcome.Status == RecycleStatus.Missing) Tell(InfoBarSeverity.Warning, FoldersText.Format("Files_Gone_Format", item.Name));
        else Notice.IsOpen = false;
    }

    private void Tell(InfoBarSeverity severity, string message)
    {
        Notice.Severity = severity;
        Notice.Message = message;
        Notice.IsOpen = true;
    }

    // ---- The self-check's ways to the menus and the marks' signs ----

    private MapRow? RowForReview(string name) => _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));

    // The keys of the menu a right click on that row asks for, top to bottom.
    internal IReadOnlyList<string>? MenuKeysForReview(string name) =>
        RowForReview(name) is { } row ? ItemMenu.Keys(BuildMenu(row)) : null;

    // The entry of that key of the row's menu, run as a click on it runs it.
    internal bool InvokeMenuForReview(string name, string key) =>
        RowForReview(name) is { } row && ItemMenu.Invoke(BuildMenu(row), key);

    // Presses the button of three dots of that row, which shows the menu; the
    // keys it holds, or null when the row is not on screen.
    internal IReadOnlyList<string>? ShowRowMenuForReview(string name)
    {
        if (RowForReview(name) is not { } row) return null;
        Rows.ScrollIntoView(row);
        Rows.UpdateLayout();
        if (Rows.ContainerFromItem(row) is not DependencyObject container) return null;
        ItemMenuButton? button = Descendants<ItemMenuButton>(container).FirstOrDefault();
        if (button is null) return null;
        button.SetPointerOver(true);
        _menuInWindowForReview = true;
        OnRowMenuClick(button, new RoutedEventArgs());
        return _shownMenu is { } menu ? ItemMenu.Keys(menu) : null;
    }

    internal void HideMenuForReview()
    {
        _shownMenu?.Hide();
        _shownMenu = null;
    }

    // The keys of the menu a right click on a node of the graph asks for; null
    // when the panel shows no graph or no node bears the name.
    internal IReadOnlyList<string>? GraphMenuKeysForReview(string? name) =>
        _graph?.MenuForReview(name) is { } menu ? ItemMenu.Keys(menu) : null;

    // The pointer over the node of that name in the graph (the middle one for
    // null), then away from it: each node's opacity, so the self-check can
    // require the node, its links' ends lit and the rest dimmed, then all lit
    // again. Null when the panel shows no graph or no node bears the name.
    internal (IReadOnlyList<(string Name, double Opacity)> Over, IReadOnlyList<(string Name, double Opacity)> Away)? GraphHoverForReview(string? name)
    {
        if (_graph?.HoverForReview(name) is not { } over) return null;
        return (over, _graph.LeaveForReview());
    }

    // The tooltip of each link's line in the panel's graph, by the neighbour's
    // name; null when the panel shows no graph.
    internal IReadOnlyList<(string Name, string? ToolTip)>? GraphLineTipsForReview() => _graph?.LineTipsForReview();

    // The lines of the panel's lists ("Cites", "Cited by") as they read, each
    // with the type beside its name. The lists are in the panel whichever form
    // the toggle shows.
    internal IReadOnlyList<string> LinkListLinesForReview()
    {
        var lines = new List<string>();
        Collect(_details);
        return lines;

        void Collect(UIElement? element)
        {
            if (element is TextBlock { Inlines.Count: > 1 } line) lines.Add(line.Text);
            else if (element is Panel panel)
                foreach (UIElement child in panel.Children) Collect(child);
        }
    }

    // Null when the row, on screen, shows the word of the mark beside its sign
    // (none for no mark); otherwise what is wrong.
    internal string? CheckMarkWordForReview(string name, FileMark mark)
    {
        if (RowForReview(name) is not { } row) return $"The item {name} is not in the map's list.";
        Rows.ScrollIntoView(row);
        Rows.UpdateLayout();
        if (Rows.ContainerFromItem(row) is not DependencyObject container) return $"The item {name} is not on screen.";
        string[] words = [FoldersText.Get("Marks_Keep"), FoldersText.Get("Marks_Delete")];
        string[] shown = [.. Descendants<TextBlock>(container)
            .Where(t => words.Contains(t.Text) && IsShown(t, container))
            .Select(t => t.Text)];
        string wanted = mark switch
        {
            FileMark.Keep => words[0],
            FileMark.Delete => words[1],
            _ => "",
        };
        if (wanted == "")
            return shown.Length == 0 ? null : $"{name} shows the word {shown[0]} in the map's list though it has no mark.";
        return shown.Contains(wanted) ? null : $"{name} shows no word {wanted} in the map's list.";
    }

    private static bool IsShown(DependencyObject element, DependencyObject container)
    {
        for (DependencyObject? e = element; e is not null && !ReferenceEquals(e, container); e = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(e))
        {
            if (e is UIElement { Visibility: Visibility.Collapsed }) return false;
        }
        return true;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T found) yield return found;
            foreach (T inner in Descendants<T>(child)) yield return inner;
        }
    }
}
