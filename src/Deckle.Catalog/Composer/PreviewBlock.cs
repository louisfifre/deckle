using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Catalog;

[ContentProperty(Name = nameof(Stage))]
public sealed partial class PreviewBlock : UserControl
{
    private readonly Grid _commandsRow;
    private readonly Border _commandsSlot;
    private readonly Border _trailingSlot;
    private readonly Border _stageSlot;
    private readonly StackPanel _empty;
    private readonly TextBlock _emptyHeader;
    private readonly TextBlock _emptyDescription;
    private readonly Border _readoutsSlot;

    public PreviewBlock()
    {
        _commandsSlot = new Border
        {
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _trailingSlot = new Border
        {
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _commandsRow = new Grid { Visibility = Visibility.Collapsed, ColumnSpacing = 8 };
        _commandsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _commandsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_trailingSlot, 1);
        _commandsRow.Children.Add(_commandsSlot);
        _commandsRow.Children.Add(_trailingSlot);

        _stageSlot = new Border { Visibility = Visibility.Collapsed };

        _emptyHeader = new TextBlock
        {
            Style = Application.Current.Resources["BodyStrongTextBlockStyle"] as Style,
            Foreground = Application.Current.Resources["TextFillColorTertiaryBrush"] as Brush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        _emptyDescription = new TextBlock
        {
            Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
            Foreground = Application.Current.Resources["TextFillColorTertiaryBrush"] as Brush,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            MaxWidth = 440,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        _empty = new StackPanel
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _empty.Children.Add(_emptyHeader);
        _empty.Children.Add(_emptyDescription);

        var layerContent = new Grid();
        layerContent.Children.Add(_stageSlot);
        layerContent.Children.Add(_empty);

        _stageLayer = new Border
        {
            Background = Application.Current.Resources["LayerFillColorDefaultBrush"] as Brush,
            BorderBrush = Application.Current.Resources["CardStrokeColorDefaultBrush"] as Brush,
            BorderThickness = new Thickness(1),
            CornerRadius = (CornerRadius)Application.Current.Resources["ControlCornerRadius"],
            Padding = new Thickness(StagePadding),
            MinHeight = StageMinHeight,
            Child = layerContent,
        };

        _readoutsSlot = new Border { Visibility = Visibility.Collapsed };

        _root = new Grid { RowSpacing = RowGap };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_commandsRow, 0);
        Grid.SetRow(_stageLayer, 1);
        Grid.SetRow(_readoutsSlot, 2);
        _root.Children.Add(_commandsRow);
        _root.Children.Add(_stageLayer);
        _root.Children.Add(_readoutsSlot);

        Content = _root;
    }

    private const double RowGap = 12;
    private const double CompactRowGap = 8;
    private const double StagePadding = 12;
    private const double StageMinHeight = 160;

    private readonly Border _stageLayer;
    private readonly Grid _root;

    public static readonly DependencyProperty CommandsProperty = DependencyProperty.Register(
        nameof(Commands), typeof(UIElement), typeof(PreviewBlock),
        new PropertyMetadata(null, (d, e) => ((PreviewBlock)d).ApplyCommands(((PreviewBlock)d)._commandsSlot, (UIElement?)e.NewValue)));

    public UIElement? Commands
    {
        get => (UIElement?)GetValue(CommandsProperty);
        set => SetValue(CommandsProperty, value);
    }

    public static readonly DependencyProperty TrailingCommandsProperty = DependencyProperty.Register(
        nameof(TrailingCommands), typeof(UIElement), typeof(PreviewBlock),
        new PropertyMetadata(null, (d, e) => ((PreviewBlock)d).ApplyCommands(((PreviewBlock)d)._trailingSlot, (UIElement?)e.NewValue)));

    public UIElement? TrailingCommands
    {
        get => (UIElement?)GetValue(TrailingCommandsProperty);
        set => SetValue(TrailingCommandsProperty, value);
    }

    public static readonly DependencyProperty StageProperty = DependencyProperty.Register(
        nameof(Stage), typeof(UIElement), typeof(PreviewBlock),
        new PropertyMetadata(null, (d, e) => ((PreviewBlock)d)._stageSlot.Child = (UIElement?)e.NewValue));

    public UIElement? Stage
    {
        get => (UIElement?)GetValue(StageProperty);
        set => SetValue(StageProperty, value);
    }

    public static readonly DependencyProperty ReadoutsProperty = DependencyProperty.Register(
        nameof(Readouts), typeof(UIElement), typeof(PreviewBlock),
        new PropertyMetadata(null, (d, e) => ((PreviewBlock)d).ApplyReadouts((UIElement?)e.NewValue)));

    public UIElement? Readouts
    {
        get => (UIElement?)GetValue(ReadoutsProperty);
        set => SetValue(ReadoutsProperty, value);
    }

    public static readonly DependencyProperty IsLiveProperty = DependencyProperty.Register(
        nameof(IsLive), typeof(bool), typeof(PreviewBlock),
        new PropertyMetadata(false, (d, _) => ((PreviewBlock)d).ApplyLive()));

    public bool IsLive
    {
        get => (bool)GetValue(IsLiveProperty);
        set => SetValue(IsLiveProperty, value);
    }

    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(PreviewBlock),
        new PropertyMetadata(false, (d, _) => ((PreviewBlock)d).ApplyCompact()));

    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    public static readonly DependencyProperty EmptyHeaderProperty = DependencyProperty.Register(
        nameof(EmptyHeader), typeof(string), typeof(PreviewBlock),
        new PropertyMetadata(string.Empty, (d, e) => ApplyText(((PreviewBlock)d)._emptyHeader, (string?)e.NewValue)));

    public string EmptyHeader
    {
        get => (string)GetValue(EmptyHeaderProperty);
        set => SetValue(EmptyHeaderProperty, value);
    }

    public static readonly DependencyProperty EmptyDescriptionProperty = DependencyProperty.Register(
        nameof(EmptyDescription), typeof(string), typeof(PreviewBlock),
        new PropertyMetadata(string.Empty, (d, e) => ApplyText(((PreviewBlock)d)._emptyDescription, (string?)e.NewValue)));

    public string EmptyDescription
    {
        get => (string)GetValue(EmptyDescriptionProperty);
        set => SetValue(EmptyDescriptionProperty, value);
    }

    private void ApplyCommands(Border slot, UIElement? element)
    {
        Fill(slot, element);
        bool any = _commandsSlot.Child is not null || _trailingSlot.Child is not null;
        _commandsRow.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyReadouts(UIElement? element)
    {
        _readoutsSlot.Child = element;
        ApplyLive();
    }

    private void ApplyCompact()
    {
        bool compact = IsCompact;
        _stageLayer.Background = compact ? null : Application.Current.Resources["LayerFillColorDefaultBrush"] as Brush;
        _stageLayer.BorderThickness = new Thickness(compact ? 0 : 1);
        _stageLayer.Padding = new Thickness(compact ? 0 : StagePadding);
        _stageLayer.MinHeight = compact ? 0 : StageMinHeight;
        _root.RowSpacing = compact ? CompactRowGap : RowGap;
        ApplyLive();
    }

    private void ApplyLive()
    {
        bool live = IsLive;
        bool compact = IsCompact;
        _stageSlot.Visibility = live || compact ? Visibility.Visible : Visibility.Collapsed;
        _empty.Visibility = live || compact ? Visibility.Collapsed : Visibility.Visible;
        _readoutsSlot.Visibility = live && _readoutsSlot.Child is not null
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private static void ApplyText(TextBlock block, string? text)
    {
        block.Text = text ?? string.Empty;
        block.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private static void Fill(Border slot, UIElement? element)
    {
        slot.Child = element;
        slot.Visibility = element is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
