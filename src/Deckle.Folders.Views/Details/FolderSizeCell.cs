using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

internal sealed class FolderSizeCell
{
    internal const string AutomationId = "DetailsFolderSize";

    private readonly Border _placeholder = new()
    {
        Width = 48,
        Height = 12,
        CornerRadius = new CornerRadius(2),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
        Background = (Brush)Application.Current.Resources["ControlFillColorSecondaryBrush"],
    };

    private readonly TextBlock _text = new()
    {
        Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
        Visibility = Visibility.Collapsed,
    };

    public FolderSizeCell()
    {
        var root = new Grid();
        root.Children.Add(_placeholder);
        root.Children.Add(_text);
        AutomationProperties.SetAutomationId(root, AutomationId);
        Element = root;
    }

    public UIElement Element { get; }

    public void Show(long bytes)
    {
        _text.Text = EntryFormat.Size(bytes, FoldersText.Culture);
        _text.Visibility = Visibility.Visible;
        _placeholder.Visibility = Visibility.Collapsed;
    }

    internal static string? TextIn(UIElement? panel)
    {
        if (Find(panel) is not Grid { Children: [_, TextBlock text] }) return null;
        return text.Visibility == Visibility.Visible ? text.Text : null;
    }

    internal static bool Exists(UIElement? panel) => Find(panel) is not null;

    private static DependencyObject? Find(DependencyObject? element)
    {
        if (element is null) return null;
        if (element is Grid && AutomationProperties.GetAutomationId(element) == AutomationId) return element;
        if (element is Panel panel)
            foreach (UIElement child in panel.Children)
                if (Find(child) is { } found) return found;
        return null;
    }
}
