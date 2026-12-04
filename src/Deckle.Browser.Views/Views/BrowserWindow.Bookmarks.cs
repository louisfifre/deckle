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
}
