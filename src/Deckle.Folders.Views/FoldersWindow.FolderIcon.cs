using Deckle.Catalog;
using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    private const double PaneIconBoxSize = 20;

    private const double PaneColumnSpacing = 14;

    private static Grid FolderItemContent(out IconChoiceView icon, UIElement name)
    {
        var grid = new Grid { ColumnSpacing = PaneColumnSpacing };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        icon = new IconChoiceView { BoxSize = PaneIconBoxSize, VerticalAlignment = VerticalAlignment.Center };
        grid.Children.Add(icon);
        Grid.SetColumn((FrameworkElement)name, 1);
        grid.Children.Add(name);
        return grid;
    }

    private static Grid GroupItemContent(out FrameworkElement chevron, UIElement name)
    {
        var grid = new Grid { ColumnSpacing = PaneColumnSpacing };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var glyph = new FontIcon
        {
            Glyph = "\uE70D",
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        };
        var box = new Grid
        {
            Width = PaneIconBoxSize,
            Height = PaneIconBoxSize,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { glyph },
        };
        chevron = box;
        grid.Children.Add(box);
        Grid.SetColumn((FrameworkElement)name, 1);
        grid.Children.Add(name);
        return grid;
    }

    private void OnFolderIconChosen(string rootPath, IconChoice choice)
    {
        if (_folders.ChangeIcon(rootPath, choice) is not { } changed) return;
        SyncFolderItems();
        Address.ShowIcon(changed);
    }

    public bool OpenIconPickerForReview()
    {
        Address.OpenIconPicker();
        return Address.IsIconPickerOpen;
    }

    public void CloseIconPickerForReview() => Address.CloseIconPicker();

    public void ChangeFolderIconForReview(string rootPath, IconChoice choice) => OnFolderIconChosen(rootPath, choice);
}
