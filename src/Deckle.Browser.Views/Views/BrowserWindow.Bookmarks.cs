using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private readonly string _bookmarksPath = Path.Combine(AppPaths.GetModuleDirectory(ModuleKey), "bookmarks.json");
    private Bookmarks _bookmarks = new();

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
            DeckleBrowserViewsSource.Log.BookmarksFileFailed("save", ExceptionTypeName.Of(ex));
        }
    }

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

    public void HideBookmarkConfirmation() => BookmarkFlyout.Hide();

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

    public void ShowBookmarks() => BookmarksFlyout.ShowAt(DownloadsButton);

    public void HideBookmarks() => BookmarksFlyout.Hide();
}
