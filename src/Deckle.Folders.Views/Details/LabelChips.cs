using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// The labels of one property drawn as chips in a wrapping ItemsRepeater: read
// only to read, or each with a button that takes it off while the person edits.
internal static class LabelChips
{
    public static ItemsRepeater Build(IReadOnlyList<string> labels, Action<string>? remove)
    {
        return new ItemsRepeater
        {
            ItemsSource = labels,
            Layout = new WrapLayout { ColumnSpacing = 6, RowSpacing = 6 },
            ItemTemplate = new ChipFactory(label => Chip(label, remove)),
        };
    }

    private static UIElement Chip(string label, Action<string>? remove)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        content.Children.Add(new TextBlock
        {
            Text = label,
            Style = Resource<Style>("CaptionTextBlockStyle"),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
        });
        if (remove is not null)
        {
            string name = FoldersText.Format("Properties_Label_Remove_Format", label);
            var button = new Button
            {
                Content = new FontIcon { Glyph = FoldersGlyphs.RemoveLabel, FontSize = 10 },
                Padding = new Thickness(4),
                MinWidth = 0,
                MinHeight = 0,
                Background = Resource<Brush>("SubtleFillColorTransparentBrush"),
                BorderThickness = new Thickness(0),
            };
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
            button.Click += (_, _) => remove(label);
            content.Children.Add(button);
        }
        return new Border
        {
            Child = content,
            Padding = new Thickness(8, 2, remove is null ? 8 : 2, 2),
            CornerRadius = new CornerRadius(4),
            Background = Resource<Brush>("ControlFillColorDefaultBrush"),
            BorderBrush = Resource<Brush>("ControlStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
        };
    }

    // Makes the chip of each label as the repeater asks; nothing is recycled,
    // a property holds few labels.
    private sealed class ChipFactory(Func<string, UIElement> make) : IElementFactory
    {
        public UIElement GetElement(ElementFactoryGetArgs args) => make((string)args.Data);

        public void RecycleElement(ElementFactoryRecycleArgs args) { }
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}
