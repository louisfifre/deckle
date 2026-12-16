using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Deckle.Core;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal sealed partial class MapView
{
    private readonly IRecycleBin _bin;

    private MenuFlyout? _shownMenu;

    private void OnRowMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: MapRow row } anchor) ShowMenu(BuildMenu(row), anchor);
    }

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
        if (_menuInWindowForReview) menu.ShouldConstrainToRootBounds = true;
        _menuInWindowForReview = false;
        menu.ShowAt(anchor);
    }

    private bool _menuInWindowForReview;

    internal MenuFlyout BuildMenu(MapRow row)
    {
        if (!SelectedRows().Any(r => r.Item.Id == row.Item.Id)) Rows.SelectedItem = row;
        return BuildMenu(row.Item, [.. SelectedRows().Select(r => r.Item)]);
    }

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

    private MapRow? RowForReview(string name) => _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));

    internal IReadOnlyList<string>? MenuKeysForReview(string name) =>
        RowForReview(name) is { } row ? ItemMenu.Keys(BuildMenu(row)) : null;

    internal bool InvokeMenuForReview(string name, string key) =>
        RowForReview(name) is { } row && ItemMenu.Invoke(BuildMenu(row), key);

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

    internal IReadOnlyList<string>? GraphMenuKeysForReview(string? name) =>
        _graph?.MenuForReview(name) is { } menu ? ItemMenu.Keys(menu) : null;

    internal (IReadOnlyList<(string Name, double Opacity)> Over, IReadOnlyList<(string Name, double Opacity)> Away)? GraphHoverForReview(string? name)
    {
        if (_graph?.HoverForReview(name) is not { } over) return null;
        return (over, _graph.LeaveForReview());
    }

    internal IReadOnlyList<(string Name, string? ToolTip)>? GraphLineTipsForReview() => _graph?.LineTipsForReview();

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
