using Deckle.Core;
using Deckle.Shell.WindowChrome;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Movies.Views;

// The added folders: the items of the pane, the menu of one, adding one and
// removing one.
public sealed partial class MoviesWindow
{
    // Segoe Fluent Icons code points.
    private const string FolderGlyph = "";  // Folder
    private const string MoreGlyph = "";    // More, the "..."
    private const string RemoveGlyph = "";  // Remove, the minus

    // The pane's items before the added folders: "All films", then its
    // separator (MoviesWindow.xaml).
    private const int PaneLeadingItems = 2;

    // The "..." button's slot at the end of an item, the same on every item,
    // shown or not.
    private const double MoreSlotWidth = 32;

    // Between an item's name and its "..." slot.
    private const double ItemColumnSpacing = 4;

    // The folders the person added, and the films read from them.
    internal FilmFolderStore Store { get; }
    internal FilmLibrary Library { get; }

    // The items in the pane, in the order of the folders.
    private readonly List<FolderItem> _placedItems = [];

    // The items of removed folders, kept for the next ones added. An item that
    // was in the pane is never let go: NavigationView still tells an item taken
    // out of MenuItems that the pane opens, and once the garbage collector has
    // taken that item, setting IsPaneOpen throws E_FAIL
    // (tests/Deckle.Folders.Tests/FolderPaneBugNotes.md). Every item is always
    // in _placedItems or here, so none is ever let go.
    private readonly Stack<FolderItem> _spareItems = new();

    private bool _paneHooked;

    // One item per added folder, after All films and its separator. The pane
    // is brought to what the store holds without being cleared: an item whose
    // folder is still there stays, a folder that has none takes a spare item or
    // a new one, and an item whose folder went becomes a spare. The store only
    // appends and removes, so a new folder's item goes last.
    private void SyncFolderItems()
    {
        HookPaneInputOnce();
        IReadOnlyList<FilmFolder> folders = Store.Folders;

        for (int i = _placedItems.Count - 1; i >= 0; i--)
        {
            FolderItem gone = _placedItems[i];
            if (folders.Any(f => FolderPaths.Comparer.Equals(f.Path, gone.Folder.Path))) continue;
            if (ReferenceEquals(Nav.SelectedItem, gone.Item)) Nav.SelectedItem = null;
            Nav.MenuItems.Remove(gone.Item);
            gone.Placed = false;
            gone.Rest();
            _placedItems.RemoveAt(i);
            _spareItems.Push(gone);
        }

        int at = PaneLeadingItems;
        foreach (FilmFolder folder in folders)
        {
            FolderItem? parts = _placedItems.FirstOrDefault(p => FolderPaths.Comparer.Equals(p.Folder.Path, folder.Path));
            if (parts is null)
            {
                parts = _spareItems.Count > 0 ? _spareItems.Pop() : NewFolderItem();
                Nav.MenuItems.Insert(at, parts.Item);
                parts.Placed = true;
                _placedItems.Add(parts);
            }
            parts.Show(folder);
            parts.SetPaneOpen(Nav.IsPaneOpen);
            at++;
        }

        // The shared width rule, plus a folder's "..." slot.
        NavigationPane.FitToLabels(Nav, item => item.Tag is FilmFolder ? ItemColumnSpacing + MoreSlotWidth : 0);
    }

    // One item and what it shows, empty until Show gives it a folder. The
    // pointer and the focus are heard by the pane for all its items
    // (HookPaneInputOnce); the item itself carries the button's click and its
    // context request.
    private FolderItem NewFolderItem()
    {
        // One line, trimmed: in the 48 px rail a wrapping name breaks at every
        // letter and stretches the item to the window's height.
        var name = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        Button more = MoreButton();

        var content = new Grid { ColumnSpacing = ItemColumnSpacing };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(MoreSlotWidth) });
        content.Children.Add(name);
        Grid.SetColumn(more, 1);
        content.Children.Add(more);

        var item = new NavigationViewItem
        {
            Content = content,
            Icon = new FontIcon { Glyph = FolderGlyph },
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        var parts = new FolderItem(item, name, more);
        more.Click += (_, _) => ShowFolderMenu(parts, more, null);
        item.ContextRequested += (_, args) =>
        {
            args.Handled = true;
            // A right click opens the menu where the pointer is, in the rail
            // as in the opened pane; the menu key and Shift+F10 give no
            // position, and the menu opens under the item.
            if (args.TryGetPosition(item, out Windows.Foundation.Point at)) ShowFolderMenu(parts, item, at);
            else ShowFolderMenu(parts, item, null);
        };
        return parts;
    }

    // "...": the item's only button, hidden until the pointer or the keyboard
    // is on the item.
    private static Button MoreButton()
    {
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Content = new FontIcon { Glyph = MoreGlyph, FontSize = 14 },
            Opacity = 0,
        };
        string label = MoviesText.Get("Folders_More");
        ToolTipService.SetToolTip(button, label);
        AutomationProperties.SetName(button, label);
        return button;
    }

    // The menu of an added folder, the same under "..." and at a right click
    // (the reduced pane has no room for "..."). It holds one entry: removing
    // asks nothing, since nothing on the disk changes and adding the folder
    // again undoes it.
    private MenuFlyout BuildFolderMenu(FolderItem parts)
    {
        string folderPath = parts.Folder.Path;
        var remove = new MenuFlyoutItem { Text = MoviesText.Get("Folders_Remove"), Icon = new FontIcon { Glyph = RemoveGlyph } };
        remove.Click += (_, _) => RemoveFolder(folderPath);
        string hint = MoviesText.Get("Folders_RemoveHint");
        ToolTipService.SetToolTip(remove, hint);
        AutomationProperties.SetHelpText(remove, hint);

        var menu = new MenuFlyout();
        menu.Items.Add(remove);
        return menu;
    }

    private void ShowFolderMenu(FolderItem parts, FrameworkElement anchor, Windows.Foundation.Point? at)
    {
        if (Store.Find(parts.Folder.Path) is null) return;
        MenuFlyout menu = BuildFolderMenu(parts);
        if (_reviewMenusInWindow)
        {
            // The self-check photographs the window: the menu is drawn inside it
            // (a menu a person opens may leave the window's edge, in a window of
            // its own). Inside the window the acrylic has nothing to blur, so
            // the menu takes the solid fill acrylic falls back to. The placement
            // is set on the flyout: options given to ShowAt let it out of the window.
            menu.ShouldConstrainToRootBounds = true;
            menu.MenuFlyoutPresenterStyle = (Style)Microsoft.UI.Xaml.Markup.XamlReader.Load(
                "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"MenuFlyoutPresenter\" "
                + "BasedOn=\"{StaticResource DefaultMenuFlyoutPresenterStyle}\">"
                + "<Setter Property=\"Background\" Value=\"{ThemeResource SolidBackgroundFillColorQuarternaryBrush}\" /></Style>");
            menu.Placement = FlyoutPlacementMode.BottomEdgeAlignedRight;
            // A tooltip is a popup of its own that ShouldConstrainToRootBounds
            // does not hold: the menu opened by Invoke gives its first entry the
            // keyboard focus, which opens that entry's tooltip on the monitor,
            // in front of the person (tests/Deckle.Movies.App.Tests/MoviesSelfCheckBugNotes.md).
            foreach (MenuFlyoutItemBase item in menu.Items) ToolTipService.SetToolTip(item, null);
            _reviewMenu = menu;
            menu.ShowAt(anchor);
            return;
        }
        if (at is { } position) menu.ShowAt(anchor, new FlyoutShowOptions { Position = position });
        // Under the anchor and flush with its right edge; the system flips it
        // above when there is no room below.
        else menu.ShowAt(anchor, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight });
    }

    private void OnNavItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (ReferenceEquals(args.InvokedItemContainer, AddFolderItem))
        {
            _ = PickAndAddFolderAsync();
            return;
        }
        if (ReferenceEquals(args.InvokedItemContainer, AllFilmsItem))
        {
            _pane.CloseIfOverPage();
            ShowAllFilms(fromPane: true);
            return;
        }
        // A folder its remove entry just forgot is not opened.
        if (args.InvokedItemContainer is NavigationViewItem { Tag: FilmFolder folder }
            && Store.Find(folder.Path) is { } known)
        {
            _pane.CloseIfOverPage();
            ShowFolder(known, fromPane: true);
        }
    }

    private async Task PickAndAddFolderAsync()
    {
        var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(AppWindow.Id);
        var picked = await picker.PickSingleFolderAsync();
        if (picked is null || string.IsNullOrEmpty(picked.Path)) return;
        _pane.CloseIfOverPage();
        AddAndOpen(picked.Path);
    }

    // The folder added shows its page. A known folder is not added twice: the
    // store answers the one it has, which opens.
    private void AddAndOpen(string path)
    {
        FilmFolder folder = Store.Add(path);
        SyncFolderItems();
        ShowFolder(folder, fromPane: false);
    }

    // Forgets the added folder, never touches the disk. Back loses every page
    // of it. Standing in it, the window moves to the folder that takes its
    // place in the pane, or the one before when it was last; with none left,
    // it goes to All films.
    private void RemoveFolder(string path)
    {
        string normalized = FolderPaths.Normalize(path);
        int index = Store.Folders.ToList().FindIndex(f => FolderPaths.Comparer.Equals(f.Path, normalized));
        if (index < 0) return;

        bool standingInIt = CurrentList is { Folder: { } shown } && FolderPaths.Comparer.Equals(shown.Path, normalized);
        Store.Remove(normalized);
        SyncFolderItems();

        IReadOnlyList<FilmFolder> left = Store.Folders;
        FilmFolder? neighbour = left.Count == 0 ? null : left[Math.Min(index, left.Count - 1)];
        if (standingInIt)
        {
            if (neighbour is null) ShowAllFilms(fromPane: true);
            else ShowFolder(neighbour, fromPane: true);
        }
        ForgetPagesOf(normalized);
        if (neighbour is not null) FocusFolderItem(neighbour);
    }

    // The removed item took the focus with it: the open pane hands it to the
    // neighbour, as a list does when one of its entries goes.
    private void FocusFolderItem(FilmFolder folder)
    {
        if (!Nav.IsPaneOpen) return;
        FindFolderItem(folder.Path)?.Item.Focus(FocusState.Programmatic);
    }

    private FolderItem? FindFolderItem(string path) =>
        _placedItems.FirstOrDefault(p => FolderPaths.Comparer.Equals(p.Folder.Path, FolderPaths.Normalize(path)));
}
