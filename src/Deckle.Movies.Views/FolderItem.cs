using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Movies.Views;

internal sealed class FolderItem(NavigationViewItem item, TextBlock name, Button more)
{
    private bool _pointerOver;
    private bool _keyboardFocus;
    private bool _paneOpen;
    private FrameworkElement? _presenter;

    public NavigationViewItem Item { get; } = item;

    public Button More { get; } = more;
    public TextBlock NameText { get; } = name;

    public FilmFolder Folder { get; private set; } = null!;

    public bool Placed { get; set; }

    public FrameworkElement Region => (_presenter ??= FindPresenter(Item)) ?? Item;

    public bool MoreShown => _paneOpen && More.Opacity > 0;

    public void Show(FilmFolder folder)
    {
        Folder = folder;
        Item.Tag = folder;
        NameText.Text = folder.Name;
        ToolTipService.SetToolTip(Item, folder.Path);
        AutomationProperties.SetName(Item, folder.Name);
        AutomationProperties.SetHelpText(Item, folder.Path);
    }

    public void Rest()
    {
        _pointerOver = false;
        _keyboardFocus = false;
        ShowMore();
    }

    public void SetPointerOver(bool over) { _pointerOver = over; ShowMore(); }
    public void SetKeyboardFocus(bool focus) { _keyboardFocus = focus; ShowMore(); }

    public void SetPaneOpen(bool open)
    {
        _paneOpen = open;
        More.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        ShowMore();
    }

    private void ShowMore() => More.Opacity = _pointerOver || _keyboardFocus ? 1 : 0;

    private static FrameworkElement? FindPresenter(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is NavigationViewItemPresenter presenter) return presenter;
            if (child is NavigationViewItem) continue;
            if (FindPresenter(child) is { } found) return found;
        }
        return null;
    }
}
