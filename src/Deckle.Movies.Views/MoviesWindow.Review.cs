using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Movies.Views;

// What the self-check drives to photograph the window in each of its states.
// Each step takes the same path a click takes; the listing a step starts is
// awaited by WaitForListingForReviewAsync, so the image shows the state settled.
public sealed partial class MoviesWindow
{
    private FilmListPage? ShownListPage => PageFrame.Content as FilmListPage;

    internal bool HasFilmFolders => Store.Folders.Count > 0;

    // As the picker's answer is taken, once it returns.
    internal Task AddFolderForReviewAsync(string path)
    {
        AddAndOpen(path);
        return Task.CompletedTask;
    }

    // As a click on All films in the pane.
    internal Task ShowAllFilmsForReviewAsync()
    {
        ShowAllFilms(fromPane: true);
        return Task.CompletedTask;
    }

    // As a click on the folder's item in the pane.
    internal Task ShowFolderForReviewAsync(string path)
    {
        FilmFolder folder = Store.Find(path) ?? throw new InvalidOperationException("That folder is not among the added ones.");
        ShowFolder(folder, fromPane: true);
        return Task.CompletedTask;
    }

    // Through the method the menu entry calls.
    internal Task RemoveFolderForReviewAsync(string path)
    {
        RemoveFolder(FolderPaths.Normalize(path));
        return Task.CompletedTask;
    }

    internal void SetPaneOpenForReview(bool open) => _pane.SetOpen(open);

    // Completes when the page shown has finished listing.
    internal Task WaitForListingForReviewAsync() => ShownListPage?.ListedForReview ?? Task.CompletedTask;

    internal int ShownFilmCountForReview => ShownListPage?.ShownFilmCount ?? 0;

    internal IReadOnlyList<string> ShownFilmNamesForReview => ShownListPage?.ShownFilmNames ?? [];

    internal string? ShownHeadingForReview => ShownListPage?.ShownHeading;

    internal bool IsUnreachableNoticeShownForReview => ShownListPage?.IsUnreachableNoticeShown ?? false;

    internal bool CanGoBackForReview => PageFrame.CanGoBack;

    internal Task GoBackForReviewAsync()
    {
        GoBack();
        return Task.CompletedTask;
    }

    internal bool IsSheetShownForReview => PageFrame.Content is FilmSheetPage;

    internal string? SheetHeadingForReview => (PageFrame.Content as FilmSheetPage)?.ShownHeading;

    internal bool IsSheetFailureShownForReview => (PageFrame.Content as FilmSheetPage)?.IsFailureShown ?? false;

    internal IReadOnlyList<(string Section, string Label, string Value, bool FormatDefault)> SheetRowsForReview =>
        (PageFrame.Content as FilmSheetPage)?.ShownRows ?? [];

    internal bool IsListShownForReview => PageFrame.Content is FilmListPage;

    internal IReadOnlyList<string> ShownFilmDetailsForReview => ShownListPage?.ShownFilmDetails ?? [];

    internal string? UnreachableTitleForReview => ShownListPage?.UnreachableTitle;

    internal bool IsEmptyAddButtonShownForReview => ShownListPage?.IsEmptyAddButtonShown ?? false;

    // ── The pane ─────────────────────────────────────────────────────────

    // The names of the folder items in the pane, in order.
    internal IReadOnlyList<string> PaneFolderNamesForReview => [.. _placedItems.Select(p => p.Folder.Name)];

    internal bool IsPaneOpenForReview => _pane.IsOpen;

    internal bool IsPaneOverPageForReview => _pane.IsOverPage;

    // How many folder names the pane draws: visible all the way up to the
    // pane, laid out with a size, and reaching past the rail's width (the rail
    // draws the icons only).
    internal int FolderNamesDrawnForReview => _placedItems.Count(p => IsNameDrawn(p));

    private bool IsNameDrawn(FolderItem parts)
    {
        FrameworkElement name = parts.NameText;
        // In the rail the item is as wide as the rail: the name is clipped away.
        if (parts.Item.ActualWidth <= Nav.CompactPaneLength + 1) return false;
        if (name.XamlRoot is null || name.ActualWidth <= 0 || name.ActualHeight <= 0) return false;
        for (DependencyObject? at = name; at is not null; at = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(at))
        {
            if (at is UIElement { Visibility: not Visibility.Visible }) return false;
            if (ReferenceEquals(at, Nav)) break;
        }
        double right = name.TransformToVisual(Nav).TransformPoint(new Windows.Foundation.Point(name.ActualWidth, 0)).X;
        return right > Nav.CompactPaneLength;
    }

    // The item of the folder shown the pane marks.
    internal string? SelectedPaneItemForReview =>
        ReferenceEquals(Nav.SelectedItem, AllFilmsItem) ? "All films"
        : _placedItems.FirstOrDefault(p => ReferenceEquals(p.Item, Nav.SelectedItem))?.Folder.Path;

    // ── The folder's menu, opened by its "..." ───────────────────────────

    private bool _reviewMenusInWindow;
    private MenuFlyout? _reviewMenu;

    // The "..." pressed as a click presses it, with the pointer over the row as
    // it would be, the menu drawn inside the window. Answers the entries the
    // menu shows, none when it did not open.
    internal async Task<IReadOnlyList<string>> OpenFolderMenuByClickForReviewAsync(string path)
    {
        if (FindFolderItem(path) is not { } parts) return [];
        _reviewMenusInWindow = true;
        CloseFolderMenuForReview();
        parts.SetPointerOver(true);
        var peer = Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(parts.More)
            ?? Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(parts.More);
        if (peer?.GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke)
            is not Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider invoke) return [];
        invoke.Invoke();

        MenuFlyoutPresenter? presenter = null;
        for (int waited = 0; waited < 2000; waited += 50)
        {
            presenter = OpenMenuPresenter();
            if (presenter is { IsLoaded: true }) break;
            await Task.Delay(50);
        }
        await Task.Delay(100);
        return presenter is null ? [] : [.. presenter.Items.OfType<MenuFlyoutItem>().Select(i => i.Text)];
    }

    internal void CloseFolderMenuForReview()
    {
        _reviewMenu?.Hide();
        _reviewMenu = null;
        foreach (FolderItem parts in _placedItems) parts.SetPointerOver(false);
    }

    private MenuFlyoutPresenter? OpenMenuPresenter()
    {
        if (Content?.XamlRoot is not { } root) return null;
        foreach (var popup in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(root))
            if (FindMenuPresenter(popup.Child) is { } found) return found;
        return null;
    }

    private static MenuFlyoutPresenter? FindMenuPresenter(DependencyObject? parent)
    {
        if (parent is null) return null;
        if (parent is MenuFlyoutPresenter self) return self;
        for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
            if (FindMenuPresenter(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i)) is { } found) return found;
        return null;
    }

    // As a click on the row.
    internal Task OpenFilmForReviewAsync(string displayName)
    {
        (ShownListPage ?? throw new InvalidOperationException("No film list is shown.")).InvokeForReview(displayName);
        return Task.CompletedTask;
    }
}
