using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Deckle.Localization;

namespace Deckle.Catalog;

[ContentProperty(Name = nameof(Body))]
public sealed partial class SettingsSection : UserControl
{
    private const double TopGap = 28;

    private readonly TextBlock _title;
    private readonly TextBlock _caption;
    private readonly HyperlinkButton _link;
    private readonly FontIcon _linkIcon;
    private readonly TextBlock _linkText;
    private readonly Button _reset;
    private readonly ContentPresenter _headerActions;
    private readonly Border _bodySlot;
    private readonly StackPanel _root;

    public event RoutedEventHandler? ResetRequested;

    public event RoutedEventHandler? LinkClicked;

    public SettingsSection()
    {
        _title = new TextBlock
        {
            Style = Application.Current.Resources["BodyStrongTextBlockStyle"] as Style,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(1, 0, 0, 0),
        };

        _reset = new Button
        {
            Style = Application.Current.Resources["SubtleButtonStyle"] as Style,
            Width = 32,
            Height = 32,
            Padding = new Thickness(0),
            Margin = new Thickness(0, -6, 0, -6),
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0,
            Visibility = Visibility.Collapsed,
            IsEnabled = false,
            Content = new FontIcon { Glyph = Glyphs.Reset, FontSize = 14 },
        };
        string resetTooltip = Loc.Get("SettingsSection_ResetTooltip");
        ToolTipService.SetToolTip(_reset, resetTooltip);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_reset, resetTooltip);
        _reset.Click += (_, e) => ResetRequested?.Invoke(this, e);

        _linkIcon = new FontIcon { FontSize = 14, Visibility = Visibility.Collapsed };
        _linkText = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        var linkContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        linkContent.Children.Add(_linkIcon);
        linkContent.Children.Add(_linkText);
        linkContent.Children.Add(new FontIcon { Glyph = Glyphs.ChevronRight, FontSize = 12 });
        _link = new HyperlinkButton
        {
            Height = 32,
            Padding = new Thickness(8, 0, 8, 0),
            Margin = new Thickness(0, -6, 0, -6),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Content = linkContent,
        };
        _link.Click += (_, e) => LinkClicked?.Invoke(this, e);

        _headerActions = new ContentPresenter { VerticalAlignment = VerticalAlignment.Center };

        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_title, 0);
        Grid.SetColumn(_headerActions, 1);
        Grid.SetColumn(_link, 2);
        Grid.SetColumn(_reset, 3);
        titleRow.Children.Add(_title);
        titleRow.Children.Add(_headerActions);
        titleRow.Children.Add(_link);
        titleRow.Children.Add(_reset);

        _caption = new TextBlock
        {
            Style = Application.Current.Resources["CaptionTextBlockStyle"] as Style,
            Foreground = Application.Current.Resources["TextFillColorSecondaryBrush"] as Brush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(1, 0, 0, 0),
            Visibility = Visibility.Collapsed,
        };

        _bodySlot = new Border { Margin = new Thickness(0, 8, 0, 0) };

        var heading = new StackPanel { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        heading.Children.Add(titleRow);
        heading.Children.Add(_caption);

        _root = new StackPanel { Margin = new Thickness(0, TopGap, 0, 0) };
        _root.Children.Add(heading);
        _root.Children.Add(_bodySlot);
        Content = _root;

        Loaded += (_, _) => ApplyTopGap();

        bool pointerOver = false, focused = false;
        void Update() => _reset.Opacity = pointerOver || focused ? 1 : 0;
        heading.PointerEntered += (_, _) => { pointerOver = true; Update(); };
        heading.PointerExited += (_, _) => { pointerOver = false; Update(); };
        _reset.GotFocus += (_, _) => { focused = true; Update(); };
        _reset.LostFocus += (_, _) => { focused = false; Update(); };
    }

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SettingsSection),
        new PropertyMetadata(string.Empty, (d, e) => ((SettingsSection)d)._title.Text = (string?)e.NewValue ?? string.Empty));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(SettingsSection),
        new PropertyMetadata(string.Empty, (d, e) => ((SettingsSection)d).ApplyCaption((string?)e.NewValue)));

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    public static readonly DependencyProperty LinkTextProperty = DependencyProperty.Register(
        nameof(LinkText), typeof(string), typeof(SettingsSection),
        new PropertyMetadata(string.Empty, (d, e) => ((SettingsSection)d).ApplyLink((string?)e.NewValue)));

    public string LinkText
    {
        get => (string)GetValue(LinkTextProperty);
        set => SetValue(LinkTextProperty, value);
    }

    public static readonly DependencyProperty LinkGlyphProperty = DependencyProperty.Register(
        nameof(LinkGlyph), typeof(string), typeof(SettingsSection),
        new PropertyMetadata(string.Empty, (d, e) => ((SettingsSection)d).ApplyLinkGlyph((string?)e.NewValue)));

    public string LinkGlyph
    {
        get => (string)GetValue(LinkGlyphProperty);
        set => SetValue(LinkGlyphProperty, value);
    }

    public static readonly DependencyProperty LinkCommandProperty = DependencyProperty.Register(
        nameof(LinkCommand), typeof(ICommand), typeof(SettingsSection),
        new PropertyMetadata(null, (d, e) => ((SettingsSection)d)._link.Command = (ICommand?)e.NewValue));

    public ICommand? LinkCommand
    {
        get => (ICommand?)GetValue(LinkCommandProperty);
        set => SetValue(LinkCommandProperty, value);
    }

    public static readonly DependencyProperty BodyProperty = DependencyProperty.Register(
        nameof(Body), typeof(UIElement), typeof(SettingsSection),
        new PropertyMetadata(null, (d, e) => ((SettingsSection)d)._bodySlot.Child = (UIElement?)e.NewValue));

    public UIElement? Body
    {
        get => (UIElement?)GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public static readonly DependencyProperty HeaderActionsProperty = DependencyProperty.Register(
        nameof(HeaderActions), typeof(UIElement), typeof(SettingsSection),
        new PropertyMetadata(null, (d, e) => ((SettingsSection)d)._headerActions.Content = e.NewValue));

    public UIElement? HeaderActions
    {
        get => (UIElement?)GetValue(HeaderActionsProperty);
        set => SetValue(HeaderActionsProperty, value);
    }

    public static readonly DependencyProperty HasResetProperty = DependencyProperty.Register(
        nameof(HasReset), typeof(bool), typeof(SettingsSection),
        new PropertyMetadata(false, (d, e) => ((SettingsSection)d)._reset.Visibility =
            (bool)e.NewValue ? Visibility.Visible : Visibility.Collapsed));

    public bool HasReset
    {
        get => (bool)GetValue(HasResetProperty);
        set => SetValue(HasResetProperty, value);
    }

    public static readonly DependencyProperty IsResetEnabledProperty = DependencyProperty.Register(
        nameof(IsResetEnabled), typeof(bool), typeof(SettingsSection),
        new PropertyMetadata(false, (d, e) => ((SettingsSection)d)._reset.IsEnabled = (bool)e.NewValue));

    public bool IsResetEnabled
    {
        get => (bool)GetValue(IsResetEnabledProperty);
        set => SetValue(IsResetEnabledProperty, value);
    }

    private void ApplyCaption(string? text)
    {
        _caption.Text = text ?? string.Empty;
        _caption.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyLink(string? text)
    {
        _linkText.Text = text ?? string.Empty;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_link, _linkText.Text);
        _link.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyLinkGlyph(string? glyph)
    {
        _linkIcon.Glyph = glyph ?? string.Empty;
        _linkIcon.Visibility = string.IsNullOrEmpty(glyph) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyTopGap()
    {
        bool underHeader = false;
        UIElement self = this;
        while (VisualTreeHelper.GetParent(self) is UserControl wrapper) self = wrapper;
        if (VisualTreeHelper.GetParent(self) is Panel panel)
        {
            int index = panel.Children.IndexOf(self);
            for (int i = index - 1; i >= 0; i--)
            {
                UIElement sibling = panel.Children[i];
                if (sibling.Visibility == Visibility.Collapsed) continue;
                if (sibling is InfoBar { IsOpen: false }) continue;
                underHeader = sibling is SettingsPageHeader;
                break;
            }
        }
        _root.Margin = new Thickness(0, underHeader ? 0 : TopGap, 0, 0);
    }
}
