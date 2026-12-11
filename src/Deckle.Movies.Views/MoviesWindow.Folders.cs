using Deckle.Core;
using Deckle.Shell.WindowChrome;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Movies.Views;

public sealed partial class MoviesWindow
{
    private const string FolderGlyph = "";
    private const string MoreGlyph = "";
    private const string RemoveGlyph = "";

    private const int PaneLeadingItems = 2;

    private const double MoreSlotWidth = 32;

    private const double ItemColumnSpacing = 4;

    internal FilmFolderStore Store { get; }
    internal FilmLibrary Library { get; }

    private readonly List<FolderItem> _placedItems = [];

    // Never release NavigationView items taken out of MenuItems: it still notifies them, and after GC setting IsPaneOpen throws E_FAIL.
    private readonly Stack<FolderItem> _spareItems = new();

    private bool _paneHooked;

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

        NavigationPane.FitToLabels(Nav, item => item.Tag is FilmFolder ? ItemColumnSpacing + MoreSlotWidth : 0);
    }

    private FolderItem NewFolderItem()
    {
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
            if (args.TryGetPosition(item, out Windows.Foundation.Point at)) ShowFolderMenu(parts, item, at);
            else ShowFolderMenu(parts, item, null);
        };
        return parts;
    }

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
            menu.ShouldConstrainToRootBounds = true;
            menu.MenuFlyoutPresenterStyle = (Style)Microsoft.UI.Xaml.Markup.XamlReader.Load(
                "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"MenuFlyoutPresenter\" "
                + "BasedOn=\"{StaticResource DefaultMenuFlyoutPresenterStyle}\">"
                + "<Setter Property=\"Background\" Value=\"{ThemeResource SolidBackgroundFillColorQuarternaryBrush}\" /></Style>");
            menu.Placement = FlyoutPlacementMode.BottomEdgeAlignedRight;
            foreach (MenuFlyoutItemBase item in menu.Items) ToolTipService.SetToolTip(item, null);
            _reviewMenu = menu;
            menu.ShowAt(anchor);
            return;
        }
        if (at is { } position) menu.ShowAt(anchor, new FlyoutShowOptions { Position = position });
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

    private void AddAndOpen(string path)
    {
        FilmFolder folder = Store.Add(path);
        SyncFolderItems();
        ShowFolder(folder, fromPane: false);
    }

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

    private void FocusFolderItem(FilmFolder folder)
    {
        if (!Nav.IsPaneOpen) return;
        FindFolderItem(folder.Path)?.Item.Focus(FocusState.Programmatic);
    }

    private FolderItem? FindFolderItem(string path) =>
        _placedItems.FirstOrDefault(p => FolderPaths.Comparer.Equals(p.Folder.Path, FolderPaths.Normalize(path)));
}
