using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// What the self-check drives in the file tool beyond a click on a display
// button: a row with its button of three dots shown, as the pointer over it
// shows it, and a mark given through the command the menu calls. Nothing here
// opens an application or File Explorer, nor sends an item to the Recycle Bin.
internal sealed partial class FilesView
{
    private ItemMenuButton? _reviewedActions;

    // False when the row is not in the folder or its container is not
    // realized.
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

    // How far the button of three dots of that row, in the shown display,
    // stands from the right edge of the row's container, and the padding that
    // container keeps on its right: the two are equal when the button sits at
    // the right edge of the row's content. Null when the row is not on screen
    // or has no button.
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

    // Selects these items as Ctrl+click on each would, in that order, so the
    // last one is the path the window keeps. False when one is not in the
    // folder.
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

    // The launcher the menu's Open and Show in File Explorer, and Enter on a
    // file, ask: the self-check puts one that only records.
    internal IFileLauncher LauncherForReview
    {
        set => _launcher = value;
    }

    // A key pressed on the rows selected, through the handler a key reaches:
    // K, X and U (marks), Enter. Delete is not taken here (it sends the rows
    // to the Recycle Bin): PressDeleteForReviewAsync presses it, on one row. False when the key was not taken.
    internal bool PressKeyForReview(Windows.System.VirtualKey key) =>
        key != Windows.System.VirtualKey.Delete && HandleItemKey(key, modified: false, shift: false);

    // The Delete key on the one row selected, through the handler the list's
    // key event reaches, which sends the row to the Recycle Bin without a
    // question, as File Explorer's Delete does. Waits for the row to leave the
    // list. Throws when the selection is not that row alone (a press would
    // send something else away), when the list does not take the key, or when
    // the row is still there after the bin has been given the time.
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

    // The entry of that key in the menu of that row, run as a click on it runs
    // it. False when the row or the entry is absent.
    internal bool InvokeMenuForReview(string name, string key) =>
        _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)) is { } row
        && ItemMenu.Invoke(BuildMenu(row), key);

    // Windows' click mode forced for the walk (null: as Windows is set), so
    // the single click is seen without changing the machine's setting.
    internal bool? SingleClickForReview { get; set; }

    // A plain click on that item, through the handler a click takes. False
    // when the row is not in the folder or its container is not realized.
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

    // The names of the rows selected now, in the list's order.
    internal IReadOnlyList<string> SelectedNamesForReview => [.. SelectedRows().Select(r => r.Name)];

    // What Sizes' review reads: the names of the rows, and every text the
    // shown list has realized on screen.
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

    // Null when the row shows its size and its share as values, not as the
    // grey shapes of a value still to come.
    internal string? CheckMeasuredForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return $"The item {name} is not in the folder.";
        if (row.SizePending || row.Size.Length == 0) return $"{name} shows no size after the measure.";
        return row.SharePercent.Length == 0 ? $"{name} shows no share after the measure." : null;
    }

    // The size text the row of that name shows in the list (empty while the
    // size is unknown); null when the folder has no such row.
    internal string? SizeTextForReview(string name) =>
        _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase))?.Size;

    // Null when the row shows its size as a value, whatever its share.
    internal string? CheckSizeShownForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return $"The item {name} is not in the folder.";
        return row.SizePending || row.Size.Length == 0 ? $"{name} shows no size though the measure reached it." : null;
    }

    // Null when the row shows grey shapes in place of its size and its share.
    internal string? CheckPendingForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return $"The item {name} is not in the folder.";
        return row.SizePending && row.SharePlaceholderVisibility == Visibility.Visible
            ? null
            : $"{name} shows no grey shape in place of its size while it is not measured.";
    }

    // The name of the first file (the folders come before it whatever the
    // sort), and the header of each section as the shown
    // control draws it (none when the items are not grouped).
    internal string? FirstNameForReview => _rows.FirstOrDefault(r => !r.Entry.IsFolder)?.Name;

    internal IReadOnlyList<string> SectionHeadersForReview => [.. _groups?.Select(g => g.Title) ?? []];

    // The first header the shown control has realized, so the image of a
    // grouped list fails without one. Null when there is one.
    internal string? CheckHeaderShownForReview()
    {
        ListViewBase items = ItemsOf(Display);
        items.UpdateLayout();
        return All<TextBlock>(items).Any(t => t.Visibility == Visibility.Visible && _groups!.Any(g => g.Title == t.Text))
            ? null
            : "No section header is on screen in the file tool.";
    }

    // The keys of the menu a right click on that row asks for, top to bottom;
    // null when the row is not in the folder.
    internal IReadOnlyList<string>? MenuKeysForReview(string name) =>
        _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)) is { } row
            ? ItemMenu.Keys(BuildMenu(row))
            : null;

    // Marks that file as the menu's Keep, Delete and Clear mark do, through
    // the same command. False when the row is not in the folder.
    internal bool MarkForReview(string name, FileMark mark)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is null) return false;
        SetMarks([row], mark);
        return true;
    }

    // Null when the row, on screen in the shown display, shows the word of the
    // mark beside its sign, and its accessible name says it; none for no mark.
    // Otherwise what is wrong, for the image that should show it to fail with.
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

    // Whether the element and each element above it, up to the container, is
    // visible, so a word in a collapsed sign does not count as shown.
    private static bool IsShown(DependencyObject element, DependencyObject container)
    {
        for (DependencyObject? e = element; e is not null && !ReferenceEquals(e, container); e = VisualTreeHelper.GetParent(e))
        {
            if (e is UIElement { Visibility: Visibility.Collapsed }) return false;
        }
        return true;
    }

    // A click on the empty part of the shown display, below its rows. True
    // when it cleared a selection and none is left.
    internal bool TapEmptyForReview() => ClearSelectionUnlessOn(ItemsOf(Display)) && SelectedRows().Count == 0;

    // Null when the item's name, on screen in the shown display, follows the
    // rule: in the list and the large rows, a tooltip with the full text when
    // the ellipsis cuts it and none when it is whole; in the gallery, the
    // tile's tooltip. Otherwise what is wrong, for the image that should show
    // it to fail with.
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

    // The names among these whose gallery tile has no preview of its content
    // yet, a picture or a text; each is scrolled into view first, which
    // realizes its tile and so asks for its preview. Empty once they all have
    // one.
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

    // The text preview of this file's gallery tile and whether it is drawn in
    // a monospace font; null while the tile has no text.
    internal (string Text, bool Monospace)? TextPreviewForReview(string name)
    {
        FileRow? row = _rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row?.PreviewText is not { } text) return null;
        string family = row.PreviewFontFamily.Source;
        return (text, family.Contains("Mono", StringComparison.OrdinalIgnoreCase) || family.Contains("Consolas", StringComparison.OrdinalIgnoreCase));
    }

    // The names among these whose large row still draws no picture, a photo's
    // or a video's, or a folder's poster; each is scrolled into view first,
    // which realizes its row and so asks for the picture. Empty once they all
    // have one.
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

    // The name as the gallery's tile of that item draws it, null when the
    // tile is not on screen.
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
