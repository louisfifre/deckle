using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Deckle.Localization;

namespace Deckle.Catalog;

public sealed partial class SettingsPageHeader : UserControl
{
    private readonly BreadcrumbBar _crumbs = new();
    private readonly TextBlock _fallbackTitle;
    private readonly TextBlock _description;
    private readonly HyperlinkButton _link;
    private readonly Button _resetAll;
    private IReadOnlyList<SettingsBreadcrumbSegment>? _resolved;
    private IReadOnlyList<SettingsBreadcrumbSegment>? _segments;

    public event RoutedEventHandler? ResetAllRequested;

    public SettingsPageHeader()
    {
        Resources.MergedDictionaries.Add(_headerBrushes);
        _crumbs.Resources["BreadcrumbBarItemThemeFontSize"] = 28d;
        _crumbs.Resources["BreadcrumbBarItemFontWeight"] = FontWeights.SemiBold;
        _crumbs.Resources["BreadcrumbBarChevronFontSize"] = 16d;
        _crumbs.Resources["BreadcrumbBarChevronPadding"] = new Thickness(8, 8, 8, 0);
        _crumbs.VerticalAlignment = VerticalAlignment.Center;
        _crumbs.ItemClicked += OnCrumbClicked;

        _fallbackTitle = new TextBlock
        {
            Style = Application.Current.Resources["TitleTextBlockStyle"] as Style,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };

        _resetAll = new Button
        {
            Style = Application.Current.Resources["SubtleButtonStyle"] as Style,
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = false,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    new FontIcon { Glyph = Glyphs.Reset, FontSize = 14 },
                    new TextBlock { Text = Loc.Get("SettingsPageHeader_ResetAll") },
                },
            },
        };
        ToolTipService.SetToolTip(_resetAll, Loc.Get("SettingsPageHeader_ResetAllTooltip"));
        _resetAll.Click += OnResetAllClick;

        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleSlot = new Grid();
        titleSlot.Children.Add(_crumbs);
        titleSlot.Children.Add(_fallbackTitle);
        Grid.SetColumn(titleSlot, 0);
        Grid.SetColumn(_resetAll, 1);
        titleRow.Children.Add(titleSlot);
        titleRow.Children.Add(_resetAll);

        _description = new TextBlock
        {
            Style = Application.Current.Resources["BodyTextBlockStyle"] as Style,
            Foreground = Application.Current.Resources["TextFillColorSecondaryBrush"] as Brush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0),
            Visibility = Visibility.Collapsed,
        };

        _link = new HyperlinkButton
        {
            Margin = new Thickness(-11, 0, 0, 0),
            Visibility = Visibility.Collapsed,
        };

        var root = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        root.Children.Add(titleRow);
        root.Children.Add(_description);
        root.Children.Add(_link);
        Content = root;

        Loaded += (_, _) => ResolveBreadcrumb();
    }

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SettingsPageHeader),
        new PropertyMetadata(string.Empty, (d, _) => ((SettingsPageHeader)d).ApplyTitle()));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(SettingsPageHeader),
        new PropertyMetadata(string.Empty, (d, e) => ((SettingsPageHeader)d).ApplyDescription((string?)e.NewValue)));

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public static readonly DependencyProperty LinkTextProperty = DependencyProperty.Register(
        nameof(LinkText), typeof(string), typeof(SettingsPageHeader),
        new PropertyMetadata(string.Empty, (d, _) => ((SettingsPageHeader)d).ApplyLink()));

    public static readonly DependencyProperty LinkUriProperty = DependencyProperty.Register(
        nameof(LinkUri), typeof(string), typeof(SettingsPageHeader),
        new PropertyMetadata(string.Empty, (d, _) => ((SettingsPageHeader)d).ApplyLink()));

    public string LinkText
    {
        get => (string)GetValue(LinkTextProperty);
        set => SetValue(LinkTextProperty, value);
    }

    public string LinkUri
    {
        get => (string)GetValue(LinkUriProperty);
        set => SetValue(LinkUriProperty, value);
    }

    public event RoutedEventHandler? LinkClicked;

    public static readonly DependencyProperty IsResetAllEnabledProperty = DependencyProperty.Register(
        nameof(IsResetAllEnabled), typeof(bool), typeof(SettingsPageHeader),
        new PropertyMetadata(false, (d, e) => ((SettingsPageHeader)d)._resetAll.IsEnabled = (bool)e.NewValue));

    public bool IsResetAllEnabled
    {
        get => (bool)GetValue(IsResetAllEnabledProperty);
        set => SetValue(IsResetAllEnabledProperty, value);
    }

    public static readonly DependencyProperty HasResetAllProperty = DependencyProperty.Register(
        nameof(HasResetAll), typeof(bool), typeof(SettingsPageHeader),
        new PropertyMetadata(true, (d, e) => ((SettingsPageHeader)d)._resetAll.Visibility =
            (bool)e.NewValue ? Visibility.Visible : Visibility.Collapsed));

    public bool HasResetAll
    {
        get => (bool)GetValue(HasResetAllProperty);
        set => SetValue(HasResetAllProperty, value);
    }

    public string? ParentPageTag { get; set; }

    public string ResetDetail { get; set; } = string.Empty;

    private readonly ResourceDictionary _headerBrushes = new()
    {
        Source = new Uri("ms-appx:///Deckle.Catalog.Themes/SettingsPageHeaderBrushes.xaml"),
    };

    private void ResolveBreadcrumb()
    {
        Type? pageType = ParentPageTag is { } parentTag ? Type.GetType(parentTag) : FindPageType();
        _resolved = pageType is null ? null : SettingsNavigation.BreadcrumbFor?.Invoke(pageType);
        ApplyTitle();
    }

    private Type? FindPageType()
    {
        DependencyObject? node = this;
        while (node is not null)
        {
            if (node is Page page) return page.GetType();
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }

    private void ApplyTitle()
    {
        _segments = _resolved is { Count: > 0 } && ParentPageTag is { } parentTag
            ? [.. _resolved.Take(_resolved.Count - 1), _resolved[^1] with { PageTag = parentTag }, new(Title, null)]
            : _resolved;

        if (_segments is { Count: > 0 })
        {
            _crumbs.ItemsSource = _segments.Select(s => s.Label).ToList();
            _crumbs.Visibility = Visibility.Visible;
            _fallbackTitle.Visibility = Visibility.Collapsed;
        }
        else
        {
            _fallbackTitle.Text = Title;
            _fallbackTitle.Visibility = Visibility.Visible;
            _crumbs.Visibility = Visibility.Collapsed;
        }
    }

    private void OnCrumbClicked(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
    {
        if (_segments is null || args.Index >= _segments.Count - 1) return;
        string? tag = _segments[args.Index].PageTag;
        if (tag is not null) SettingsNavigation.GoToPage?.Invoke(tag);
    }

    private void ApplyDescription(string? text)
    {
        _description.Text = text ?? string.Empty;
        _description.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyLink()
    {
        bool shown = !string.IsNullOrEmpty(LinkText);
        _link.Content = LinkText;
        _link.NavigateUri = Uri.TryCreate(LinkUri, UriKind.Absolute, out Uri? uri) ? uri : null;
        _link.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        _link.Click -= OnLinkClick;
        if (shown && _link.NavigateUri is null) _link.Click += OnLinkClick;
    }

    private void OnLinkClick(object sender, RoutedEventArgs e) => LinkClicked?.Invoke(this, e);

    private async void OnResetAllClick(object sender, RoutedEventArgs e)
    {
        bool confirmed = await ConfirmationService.RequestAsync(
            XamlRoot,
            new ConfirmationRequest(
                Loc.Get("SettingsPageHeader_ResetAllDialogTitle"),
                ResetAllWording.Body(Loc.Get("SettingsPageHeader_ResetAllDialogBody"), ResetDetail),
                Loc.Get("SettingsPageHeader_ResetAll"),
                IsDestructive: true));
        if (!confirmed) return;
        ResetAllRequested?.Invoke(this, e);
    }
}
