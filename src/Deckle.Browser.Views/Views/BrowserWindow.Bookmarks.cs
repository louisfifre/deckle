using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Browser.Views;

// ─── Browser window: bookmarks ───────────────────────────────────────────────
//
// Ctrl+D keeps the shown page (http or https only: on an empty tab or any other
// page nothing happens) and confirms it in place with a small flyout anchored at
// the address field: the name in a text box (Enter, or the flyout closing, renames;
// a blank name is refused by the store and the old one stays) and a Remove button.
// The list is Ctrl+Shift+O (the second half of this file). The list is saved at
// each change, in a file beside the history; a private window and an app's window
// keep theirs in memory only. Nothing a bookmark shows (address, name) enters the
// log: the gestures are names, the file's failures an exception type.
public sealed partial class BrowserWindow
{
    private readonly string _bookmarksPath = Path.Combine(AppPaths.GetModuleDirectory(ModuleKey), "bookmarks.json");
    private Bookmarks _bookmarks = new();

    // The bookmark the confirmation flyout is about, and where the focus was.
    private string _confirmedUrl = "";
    private bool _confirmedRemoved;
    private Control? _focusBeforeConfirmation;
    private int _confirmationsClosed;

    private void InitBookmarks()
    {
        if (KeepsSession)
        {
            _bookmarks = BookmarkStore.Load(_bookmarksPath, out string? reason);
            if (reason is not null) DeckleBrowserViewsSource.Log.BookmarksFileFailed("load", reason);
        }
        _bookmarks.Changed += (_, _) => SaveBookmarks();
    }

    private void SaveBookmarks()
    {
        if (!KeepsSession) return;
        try { BookmarkStore.Save(_bookmarks, _bookmarksPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleBrowserViewsSource.Log.BookmarksFileFailed("save", ex.GetType().Name);
        }
    }

    // ── Ctrl+D ───────────────────────────────────────────────────────────────

    // The page is kept and confirmed beside the address field, which is not there in the
    // rail: the panel opens first, as for the address shortcut.
    private void AddBookmark()
    {
        using var gesture = new GestureScope(BrowserGesture.BookmarkAdd);
        if (_shown is null || Bookmarks.KeyOf(_shown.Item.Url) is not { } url)
        {
            gesture.Outcome = "refused";
            return;
        }
        string title = _shown.Title.Length > 0 ? _shown.Title : _shown.Item.Title;
        if (string.IsNullOrWhiteSpace(title)) title = SiteName.Display(new Uri(url));
        // A page kept again keeps the name the person gave it: only a first keeping takes the page's title.
        if (_bookmarks.Find(url) is { Title.Length: > 0 } known) title = known.Title;
        _bookmarks.Add(url, title, DateTimeOffset.UtcNow, out bool added);
        _focusBeforeConfirmation = Content?.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as Control : null;
        _confirmedUrl = url;
        _confirmedRemoved = false;
        BookmarkStatus.Text = BrowserText.Get(added ? "Bookmark_Added" : "Bookmark_Already");
        BookmarkNameBox.Text = _bookmarks.Find(url)?.Title ?? title;
        BookmarkFlyout.ShouldConstrainToRootBounds = true;
        if (AddressRow.Visibility != Visibility.Visible)
        {
            _pane.SetOpen(true);
            DispatcherQueue.TryEnqueue(() => BookmarkFlyout.ShowAt(AddressBox));
            return;
        }
        BookmarkFlyout.ShowAt(AddressBox);
    }

    private void OnBookmarkFlyoutOpened(object sender, object e)
    {
        BookmarkNameBox.Focus(FocusState.Programmatic);
        BookmarkNameBox.SelectAll();
    }

    // The name in the box is kept when the flyout closes, however it closes (Enter, Escape, a click
    // outside); the focus then goes back to where it was.
    private void OnBookmarkFlyoutClosed(object sender, object e)
    {
        _confirmationsClosed++;
        if (!_confirmedRemoved) RenameConfirmed();
        Control? back = _focusBeforeConfirmation;
        _focusBeforeConfirmation = null;
        if (back is { IsLoaded: true }) back.Focus(FocusState.Programmatic);
        else _shown?.View?.Focus(FocusState.Programmatic);
    }

    private void RenameConfirmed()
    {
        string name = BookmarkNameBox.Text;
        if (_bookmarks.Find(_confirmedUrl) is not { } known || known.Title == name.Trim()) return;
        using var gesture = new GestureScope(BrowserGesture.BookmarkRename);
        if (!_bookmarks.Rename(_confirmedUrl, name)) gesture.Outcome = "refused";
    }

    private void OnBookmarkNameKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        HideBookmarkConfirmation();
    }

    private void OnBookmarkRemoveClick(object sender, RoutedEventArgs e) => RemoveConfirmed();

    private void RemoveConfirmed()
    {
        using var gesture = new GestureScope(BrowserGesture.BookmarkRemove);
        _confirmedRemoved = true;
        _bookmarks.Remove(_confirmedUrl);
        HideBookmarkConfirmation();
    }

    /// <summary>Closes the confirmation flyout.</summary>
    public void HideBookmarkConfirmation() => BookmarkFlyout.Hide();

    // ── Ctrl+Shift+O ─────────────────────────────────────────────────────────
    //
    // The list flyout is built as the history one and anchored at the same button.
    // A click on a line goes there in the shown tab, or in a new tab when none is shown,
    // and closes the flyout. A line's menu (More options, right-click, the context-menu
    // key) renames it (its name becomes a text box: Enter keeps, Escape cancels) or removes it.
    private readonly System.Collections.ObjectModel.ObservableCollection<BookmarkLine> _bookmarkLines = [];
    private Control? _focusBeforeList;

    private void OnBookmarksOpening(object sender, object e)
    {
        using var gesture = new GestureScope(BrowserGesture.BookmarksOpen);
        _bookmarkLines.Clear();
        foreach (Bookmark bookmark in _bookmarks.Items)
            _bookmarkLines.Add(new BookmarkLine(bookmark, SiteName.Display(new Uri(bookmark.Url)), _isPrivate ? null : FaviconPath(bookmark.Url)));
        BookmarksList.ItemsSource = _bookmarkLines;
        ShowBookmarksEmptyIfNone();
    }

    private void ShowBookmarksEmptyIfNone()
    {
        BookmarksEmpty.Visibility = _bookmarkLines.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BookmarksList.Visibility = _bookmarkLines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    // The focus goes back to where it was, however the flyout closes.
    private void OnBookmarksClosed(object sender, object e)
    {
        foreach (BookmarkLine line in _bookmarkLines) line.IsEditing = false;
        Control? back = _focusBeforeList;
        _focusBeforeList = null;
        if (back is { IsLoaded: true }) back.Focus(FocusState.Programmatic);
        else _shown?.View?.Focus(FocusState.Programmatic);
    }

    private void OnBookmarksItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is BookmarkLine line) OpenBookmarkLine(line);
    }

    private void OpenBookmarkLine(BookmarkLine line)
    {
        using var gesture = new GestureScope(BrowserGesture.BookmarkChosen);
        HideBookmarks();
        if (_shown is null) AddTab(line.Url);
        else if (ShownCore is { } core) core.Navigate(line.Url);
        else _shown.Item.Url = line.Url;
    }

    // Escape in the list closes the flyout (a line's own box handles its Escape first).
    private void OnBookmarksKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape) return;
        e.Handled = true;
        HideBookmarks();
    }

    private void OnBookmarkRenameClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: BookmarkLine line }) BeginRenameLine(line);
    }

    private void OnBookmarkRemoveItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: BookmarkLine line }) RemoveBookmarkLine(line);
    }

    private void BeginRenameLine(BookmarkLine line)
    {
        line.IsEditing = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (BookmarksList.ContainerFromItem(line) is not DependencyObject container) return;
            if (FindAll<TextBox>(container).FirstOrDefault() is not { } box) return;
            box.Focus(FocusState.Programmatic);
            box.SelectAll();
        });
    }

    private void OnBookmarkLineNameKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: BookmarkLine line } box) return;
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            CommitRenameLine(line, box.Text);
        }
        else if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            line.IsEditing = false;
        }
    }

    // Leaving the box any other way cancels, as Escape does.
    private void OnBookmarkLineNameLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { Tag: BookmarkLine line }) line.IsEditing = false;
    }

    private void CommitRenameLine(BookmarkLine line, string name)
    {
        using var gesture = new GestureScope(BrowserGesture.BookmarkRename);
        if (_bookmarks.Rename(line.Url, name)) line.Title = _bookmarks.Find(line.Url)!.Title;
        else gesture.Outcome = "refused";
        line.IsEditing = false;
    }

    private void RemoveBookmarkLine(BookmarkLine line)
    {
        using var gesture = new GestureScope(BrowserGesture.BookmarkRemove);
        _bookmarks.Remove(line.Url);
        _bookmarkLines.Remove(line);
        ShowBookmarksEmptyIfNone();
    }

    // Ctrl+Shift+O: the list anchors at the downloads button, so the panel opens first in
    // the rail, as for Ctrl+H.
    private void OpenBookmarks()
    {
        _focusBeforeList = Content?.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as Control : null;
        if (!_pane.IsOpen)
        {
            _pane.SetOpen(true);
            DispatcherQueue.TryEnqueue(ShowBookmarks);
            return;
        }
        ShowBookmarks();
    }

    /// <summary>Opens the bookmarks flyout, anchored where the downloads one is.</summary>
    public void ShowBookmarks() => BookmarksFlyout.ShowAt(DownloadsButton);

    /// <summary>Closes the bookmarks flyout.</summary>
    public void HideBookmarks() => BookmarksFlyout.Hide();
}
