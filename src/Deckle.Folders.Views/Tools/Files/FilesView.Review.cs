using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

internal sealed partial class FilesView
{
    private ItemMenuButton? _reviewedActions;

    internal bool ShowRowActionsForReview(string name)
    {
        HideRowActionsForReview();
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return false;
        var items = ItemsOf(Display);
        items.ScrollIntoView(row);
        items.UpdateLayout();
        if (items.ContainerFromItem(row) is not DependencyObject container) return false;
        _reviewedActions = Find<ItemMenuButton>(container);
        _reviewedActions?.SetPointerOver(true);
        return _reviewedActions is not null;
    }

    internal (double Gap, double Padding)? RowMenuGapForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return null;
        var items = ItemsOf(Display);
        items.ScrollIntoView(row);
        items.UpdateLayout();
        if (items.ContainerFromItem(row) is not Control container) return null;
        if (Find<ItemMenuButton>(container) is not { ActualWidth: > 0 } button) return null;
        Windows.Foundation.Rect box = button.TransformToVisual(container)
            .TransformBounds(new Windows.Foundation.Rect(0, 0, button.ActualWidth, button.ActualHeight));
        return (container.ActualWidth - box.Right, container.Padding.Right);
    }

    internal void HideRowActionsForReview()
    {
        _reviewedActions?.SetPointerOver(false);
        _reviewedActions = null;
    }

    internal bool SelectForReview(IReadOnlyList<string> names)
    {
        FileRow?[] rows = [.. names.Select(n => _rows.FirstOrDefault(r => string.Equals(r.Name, n, StringComparison.OrdinalIgnoreCase)))];
        if (rows.Any(r => r is null)) return false;
        ListViewBase items = ItemsOf(Display);
        items.SelectedItems.Clear();
        foreach (FileRow? row in rows) items.SelectedItems.Add(row);
        items.ScrollIntoView(rows[^1]);
        return true;
    }

    internal IFileLauncher LauncherForReview
    {
        set => _launcher = value;
    }

    internal bool PressKeyForReview(Windows.System.VirtualKey key) =>
        key != Windows.System.VirtualKey.Delete && HandleItemKey(key, modified: false, shift: false);

    internal async Task PressDeleteForReviewAsync(string name)
    {
        if (!SelectedNamesForReview.SequenceEqual([name], StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"The list has [{string.Join(", ", SelectedNamesForReview)}] selected, not {name} alone, so Delete was not pressed.");
        if (!HandleItemKey(Windows.System.VirtualKey.Delete, modified: false, shift: false))
            throw new InvalidOperationException("The list did not take the Delete key on its selection.");
        for (int waited = 0; waited < 10000; waited += 100)
        {
            if (!RowNamesForReview.Contains(name, StringComparer.OrdinalIgnoreCase)) return;
            await Task.Delay(100);
        }
        throw new InvalidOperationException($"The row {name} was still in the list after the Delete key.");
    }

    internal bool InvokeMenuForReview(string name, string key) =>
        _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)) is { } row
        && ItemMenu.Invoke(BuildMenu(row), key);

    internal bool? SingleClickForReview { get; set; }

    internal bool ClickItemForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return false;
        ListViewBase items = ItemsOf(Display);
        items.ScrollIntoView(row);
        items.UpdateLayout();
        if (items.ContainerFromItem(row) is not FrameworkElement container) return false;
        if (IsSingleClick()) TapItem(container, items, row);
        return true;
    }

    internal int RowCountForReview => _rows.Count;

    internal IReadOnlyList<string> SelectedNamesForReview => [.. SelectedRows().Select(r => r.Name)];

    internal IReadOnlyList<string> RowNamesForReview => [.. _rows.Select(r => r.Name)];

    internal IReadOnlyList<string> TextsForReview
    {
        get
        {
            ListViewBase items = ItemsOf(Display);
            items.UpdateLayout();
            return [.. All<TextBlock>(items).Where(t => t.Visibility == Visibility.Visible).Select(t => t.Text)];
        }
    }

    internal string? CheckMeasuredForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return $"The item {name} is not in the folder.";
        if (row.SizePending || row.Size.Length == 0) return $"{name} shows no size after the measure.";
        return row.SharePercent.Length == 0 ? $"{name} shows no share after the measure." : null;
    }

    internal string? SizeTextForReview(string name) =>
        _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase))?.Size;

    internal string? CheckSizeShownForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return $"The item {name} is not in the folder.";
        return row.SizePending || row.Size.Length == 0 ? $"{name} shows no size though the measure reached it." : null;
    }

    internal string? CheckPendingForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return $"The item {name} is not in the folder.";
        return row.SizePending && row.SharePlaceholderVisibility == Visibility.Visible
            ? null
            : $"{name} shows no grey shape in place of its size while it is not measured.";
    }

    internal string? FirstNameForReview => _rows.FirstOrDefault(r => !r.Entry.IsFolder)?.Name;

    internal IReadOnlyList<string> SectionHeadersForReview => [.. _groups?.Select(g => g.Title) ?? []];

    internal string? CheckHeaderShownForReview()
    {
        ListViewBase items = ItemsOf(Display);
        items.UpdateLayout();
        return All<TextBlock>(items).Any(t => t.Visibility == Visibility.Visible && _groups!.Any(g => g.Title == t.Text))
            ? null
            : "No section header is on screen in the file tool.";
    }

    internal IReadOnlyList<string>? MenuKeysForReview(string name) =>
        _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)) is { } row
            ? ItemMenu.Keys(BuildMenu(row))
            : null;

    internal bool MarkForReview(string name, FileMark mark)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return false;
        SetMarks([row], mark);
        return true;
    }

    internal string? CheckMarkWordForReview(string name, FileMark mark)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return $"The item {name} is not in the folder.";
        ListViewBase items = ItemsOf(Display);
        items.ScrollIntoView(row);
        items.UpdateLayout();
        if (items.ContainerFromItem(row) is not DependencyObject container) return $"The item {name} is not on screen.";
        string[] words = [FoldersText.Get("Marks_Keep"), FoldersText.Get("Marks_Delete")];
        string[] shown = [.. All<TextBlock>(container)
            .Where(t => t.Visibility == Visibility.Visible && words.Contains(t.Text) && IsShown(t, container))
            .Select(t => t.Text)];
        string wanted = mark switch
        {
            FileMark.Keep => words[0],
            FileMark.Delete => words[1],
            _ => "",
        };
        if (wanted == "")
            return shown.Length == 0 ? null : $"{name} shows the word {shown[0]} in the {Display} display though it has no mark.";
        if (!shown.Contains(wanted)) return $"{name} shows no word {wanted} in the {Display} display (its row holds the mark {row.Mark}).";
        bool named = All<FrameworkElement>(container)
            .Any(f => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(f) == row.AccessibleName);
        return named && row.AccessibleName.Contains(wanted) ? null : $"The accessible name of {name} does not say {wanted}.";
    }

    private static bool IsShown(DependencyObject element, DependencyObject container)
    {
        for (DependencyObject? e = element; e is not null && !ReferenceEquals(e, container); e = VisualTreeHelper.GetParent(e))
        {
            if (e is UIElement { Visibility: Visibility.Collapsed }) return false;
        }
        return true;
    }

    internal bool TapEmptyForReview() => ClearSelectionUnlessOn(ItemsOf(Display)) && SelectedRows().Count == 0;

    internal string? CheckNameToolTipForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return $"The item {name} is not in the folder.";
        ListViewBase items = ItemsOf(Display);
        items.ScrollIntoView(row);
        items.UpdateLayout();
        if (items.ContainerFromItem(row) is not DependencyObject container) return $"The item {name} is not on screen.";
        if (All<TextBlock>(container).FirstOrDefault(t => t.Text == row.Name && TrimmedNameToolTip.GetIsEnabled(t)) is { } shown)
        {
            object? tip = ToolTipService.GetToolTip(shown);
            if (shown.IsTextTrimmed) return tip as string == row.Name ? null : $"The name of {name} is cut in the {Display} display and has no tooltip.";
            return tip is null ? null : $"The name of {name} is whole in the {Display} display and still has a tooltip.";
        }
        foreach (FrameworkElement element in All<FrameworkElement>(container))
        {
            if (ToolTipService.GetToolTip(element) is string text && text == row.Name) return null;
        }
        return $"The name of {name} has no tooltip in the {Display} display.";
    }

    internal IReadOnlyList<string> MissingPreviewsForReview(IReadOnlyList<string> names)
    {
        ListViewBase items = ItemsOf(Display);
        var missing = new List<string>();
        foreach (string name in names)
        {
            FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
            if (row is null || Display != FileListDisplay.Gallery)
            {
                missing.Add(name);
                continue;
            }
            items.ScrollIntoView(row);
            if (row.Thumbnail is null && row.PreviewText is null) missing.Add(name);
        }
        return missing;
    }

    internal (string Text, bool Monospace)? TextPreviewForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row?.PreviewText is not { } text) return null;
        string family = row.PreviewFontFamily.Source;
        return (text, family.Contains("Mono", StringComparison.OrdinalIgnoreCase) || family.Contains("Consolas", StringComparison.OrdinalIgnoreCase));
    }

    internal IReadOnlyList<string> MissingLargePicturesForReview(IReadOnlyList<string> names)
    {
        ListViewBase items = ItemsOf(Display);
        var missing = new List<string>();
        foreach (string name in names)
        {
            FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
            if (row is null || Display != FileListDisplay.LargeRows)
            {
                missing.Add(name);
                continue;
            }
            items.ScrollIntoView(row);
            if (row.LargeThumbnail is null) missing.Add(name);
        }
        return missing;
    }

    internal string? GalleryNameForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null || Display != FileListDisplay.Gallery) return null;
        Gallery.ScrollIntoView(row);
        Gallery.UpdateLayout();
        return Gallery.ContainerFromItem(row) is DependencyObject container
            ? All<TextBlock>(container).FirstOrDefault(t => t.MaxLines == 2)?.Text
            : null;
    }

    private static IEnumerable<T> All<T>(DependencyObject element) where T : DependencyObject
    {
        if (element is T found) yield return found;
        int count = VisualTreeHelper.GetChildrenCount(element);
        for (int i = 0; i < count; i++)
        {
            foreach (T inner in All<T>(VisualTreeHelper.GetChild(element, i))) yield return inner;
        }
    }

    private static T? Find<T>(DependencyObject element) where T : DependencyObject
    {
        if (element is T found) return found;
        int count = VisualTreeHelper.GetChildrenCount(element);
        for (int i = 0; i < count; i++)
        {
            if (Find<T>(VisualTreeHelper.GetChild(element, i)) is { } inner) return inner;
        }
        return null;
    }
}
