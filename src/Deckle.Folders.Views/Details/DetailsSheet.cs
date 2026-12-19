using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

public sealed class DetailsSheet
{
    private readonly StackPanel _root = new();

    public DetailsSheet(string kind, string title)
    {
        var head = new StackPanel { Spacing = 2 };
        head.Children.Add(new TextBlock
        {
            Text = kind,
            Style = Resource<Style>("CaptionTextBlockStyle"),
            Foreground = Resource<Brush>("TextFillColorSecondaryBrush"),
        });
        head.Children.Add(new TextBlock
        {
            Text = title,
            Style = Resource<Style>("SubtitleTextBlockStyle"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        });
        ToolTipService.SetToolTip(head.Children[1], title);

        _head.Padding = new Thickness(16, 16, 16, 12);
        _head.ColumnSpacing = 8;
        _head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _head.Children.Add(head);
        _root.Children.Add(_head);
    }

    private readonly Grid _head = new();

    public UIElement Element => _root;

    public DetailsSheet AddToHead(FrameworkElement action)
    {
        action.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(action, 1);
        _head.Children.Add(action);
        return this;
    }

    internal object? Handle
    {
        get => _root.Tag;
        set => _root.Tag = value;
    }

    internal static object? HandleOf(UIElement? panel) => (panel as FrameworkElement)?.Tag;

    public DetailsSheet Section(string title, params (string Label, string? Value)[] rows) =>
        Rows(title, [.. rows.Select(r => (r.Label, r.Value is null ? null : ValueText(r.Value)))]);

    public DetailsSheet Section(string title, params (string Label, string? Value, string? ToolTip)[] rows) =>
        Rows(title, [.. rows.Select(r =>
        {
            if (r.Value is null) return (r.Label, (UIElement?)null);
            TextBlock text = ValueText(r.Value);
            if (r.ToolTip is not null) ToolTipService.SetToolTip(text, r.ToolTip);
            return (r.Label, text);
        })]);

    internal DetailsSheet RowsSection(string title, params (string Label, UIElement? Value)[] rows) => Rows(title, rows);

    private static TextBlock ValueText(string value) => new()
    {
        Text = value,
        Style = Resource<Style>("CaptionTextBlockStyle"),
        TextWrapping = TextWrapping.Wrap,
        IsTextSelectionEnabled = true,
    };

    private DetailsSheet Rows(string title, IReadOnlyList<(string Label, UIElement? Value)> rows)
    {
        var section = new StackPanel
        {
            Padding = new Thickness(16, 16, 16, 12),
            Spacing = 8,
            BorderBrush = Resource<Brush>("DividerStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
        };
        section.Children.Add(new TextBlock { Text = title, Style = Resource<Style>("BodyStrongTextBlockStyle") });

        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 4 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        int row = 0;
        foreach ((string label, UIElement? value) in rows)
        {
            if (value is null) continue;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock
            {
                Text = label,
                Style = Resource<Style>("CaptionTextBlockStyle"),
                Foreground = Resource<Brush>("TextFillColorSecondaryBrush"),
            };
            Grid.SetRow(l, row);
            Grid.SetRow((FrameworkElement)value, row);
            Grid.SetColumn((FrameworkElement)value, 1);
            grid.Children.Add(l);
            grid.Children.Add((FrameworkElement)value);
            row++;
        }
        section.Children.Add(grid);
        _root.Children.Add(section);
        return this;
    }

    public DetailsSheet Section(string title, UIElement content)
    {
        SectionOf(title, content);
        return this;
    }

    internal StackPanel SectionOf(string title, UIElement content)
    {
        var section = new StackPanel
        {
            Padding = new Thickness(16, 16, 16, 12),
            Spacing = 8,
            BorderBrush = Resource<Brush>("DividerStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
        };
        section.Children.Add(new TextBlock { Text = title, Style = Resource<Style>("BodyStrongTextBlockStyle") });
        section.Children.Add(content);
        _root.Children.Add(section);
        return section;
    }

    internal bool InsertUnderLastTitle(UIElement line)
    {
        if (_root.Children.Count == 0 || _root.Children[^1] is not StackPanel { Children.Count: > 0 } section) return false;
        section.Children.Insert(1, line);
        return true;
    }

    internal static bool? LineShown(UIElement? panel, string text)
    {
        if (panel is TextBlock block) return block.Text == text ? block.Visibility == Visibility.Visible : null;
        if (panel is Panel parent)
            foreach (UIElement child in parent.Children)
                if (LineShown(child, text) is { } found) return found;
        return null;
    }

    internal static IReadOnlyList<string> SectionTitles(UIElement? panel)
    {
        var titles = new List<string>();
        Collect(panel, titles);
        return titles;

        static void Collect(UIElement? element, List<string> titles)
        {
            if (element is not StackPanel stack) return;
            if (stack.BorderThickness.Top > 0 && stack.Children is [TextBlock title, ..])
            {
                if (stack.Visibility == Visibility.Visible) titles.Add(title.Text);
            }
            else foreach (UIElement child in stack.Children) Collect(child, titles);
        }
    }

    internal static (string Text, string? ToolTip)? ValueOf(UIElement? panel, string label)
    {
        if (panel is Grid grid)
        {
            foreach (UIElement child in grid.Children)
            {
                if (child is not TextBlock { } name || name.Text != label || Grid.GetColumn(name) != 0) continue;
                foreach (UIElement other in grid.Children)
                    if (other is TextBlock value && Grid.GetColumn(value) == 1 && Grid.GetRow(value) == Grid.GetRow(name))
                        return (value.Text, ToolTipService.GetToolTip(value) as string);
            }
            return null;
        }
        if (panel is Panel parent)
            foreach (UIElement child in parent.Children)
                if (ValueOf(child, label) is { } found) return found;
        return null;
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}
