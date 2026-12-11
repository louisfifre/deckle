using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

internal static class MapPanelSection
{
    public static UIElement Create(string title, UIElement content)
    {
        var section = new StackPanel
        {
            Padding = new Thickness(16, 16, 16, 12),
            Spacing = 8,
            BorderBrush = (Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(0, 1, 0, 0),
        };
        var heading = new TextBlock
        {
            Text = title,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            VerticalAlignment = VerticalAlignment.Center,
        };
        section.Children.Add(heading);
        section.Children.Add(content);
        return section;
    }
}
