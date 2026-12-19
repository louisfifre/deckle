using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal sealed partial class AddressBar : UserControl
{
    private enum AddressMode { Short, Full, Text }

    private FolderPlace? _place;
    private AddressShortForm? _short;
    private AddressMode _mode = AddressMode.Short;
    private bool _atHome;
    private bool _dialogOpen;
    private bool _chevronListOpen;
    private int _suggestionRequest;

    public AddressBar()
    {
        InitializeComponent();
        HomeLabel.Text = FoldersText.Get("Nav_Home");
        AutomationProperties.SetName(PathBox, FoldersText.Get("Address_Label"));
    }

    public AddedFolderStore? Folders { get; set; }

    public event Action<FolderPlace>? NavigateRequested;

    public bool IsEditing => _mode == AddressMode.Text;

    public bool IsFull => _mode == AddressMode.Full;

    private static AddressMode RestMode => AddressMode.Full;

    public static readonly DependencyProperty TrailingContentProperty = DependencyProperty.Register(
        nameof(TrailingContent), typeof(UIElement), typeof(AddressBar),
        new PropertyMetadata(null, (d, e) => ((AddressBar)d).TrailingHost.Content = e.NewValue));

    public UIElement? TrailingContent
    {
        get => (UIElement?)GetValue(TrailingContentProperty);
        set => SetValue(TrailingContentProperty, value);
    }

    public void ShowHome()
    {
        _place = null;
        _short = null;
        _atHome = true;
        Crumbs.ItemsSource = null;
        SetMode(AddressMode.Short);
    }

    public async Task ShowAsync(FolderPlace place)
    {
        _place = place;
        _atHome = false;
        _short = AddressShortForm.Of(place);
        DriveLabel.Text = _short.DriveLabel ?? "";
        ShowIcon(place.Root);
        SetMode(RestMode);
        IReadOnlyList<PathSegment> segments = place.Segments;
        Crumbs.ItemsSource = segments
            .Select(s => new AddressCrumb(s, new FolderPlace(place.Root, s.Path), true))
            .ToList();
        FitSegmentNames();
        bool[] hasSubfolders = await Task.Run(() => segments.Select(s => FolderListing.Subfolders(s.Path).Count > 0).ToArray());
        if (!ReferenceEquals(_place, place)) return;

        Crumbs.ItemsSource = segments
            .Select((s, i) => new AddressCrumb(s, new FolderPlace(place.Root, s.Path), hasSubfolders[i]))
            .ToList();
        FitSegmentNames();
    }

    private void SetMode(AddressMode mode)
    {
        _mode = mode;
        bool text = mode == AddressMode.Text;
        PathBox.Visibility = text ? Visibility.Visible : Visibility.Collapsed;
        SegmentsMode.Visibility = text ? Visibility.Collapsed : Visibility.Visible;
        ApplyMode();
    }

    private void ApplyMode()
    {
        bool folder = !_atHome && _short is not null;
        bool full = _mode == AddressMode.Full;
        IconButton.Visibility = Show(folder);
        HomeIcon.Visibility = Show(_atHome);
        HomeLabel.Visibility = Show(_atHome);
        DrivePrefix.Visibility = Show(folder && _short!.DriveLabel is not null);
        Crumbs.Visibility = Show(folder && full);
        FitSegmentNames();
    }

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    public void EditAddress()
    {
        if (_place is not null || _atHome) EnterTextMode();
    }

    public void OpenFull()
    {
        if (_place is null || _mode == AddressMode.Text) return;
        SetMode(AddressMode.Full);
        Focus(FocusState.Programmatic);
    }

    public bool OpenChevronListForReview(int segmentIndex)
    {
        if (_place is null || segmentIndex >= _place.Segments.Count) return false;
        string path = _place.Segments[segmentIndex].Path;
        Button? button = FindChevron(Crumbs, path);
        if (button is null) return false;
        ShowChevronList(button, forReview: true);
        return _chevronListOpen;
    }

    private static Button? FindChevron(DependencyObject root, string path)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is Button { Tag: AddressCrumb crumb } b && FolderPaths.Comparer.Equals(crumb.Place.Path, path)) return b;
            if (FindChevron(child, path) is { } found) return found;
        }
        return null;
    }

    private void OnCrumbClicked(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
    {
        if (args.Item is AddressCrumb crumb && !crumb.Place.Equals(_place))
            NavigateRequested?.Invoke(crumb.Place);
    }

    private void OnChevronClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button button) ShowChevronList(button, forReview: false);
    }

    private void ShowChevronList(Button button, bool forReview)
    {
        if (button.Tag is not AddressCrumb crumb || _place is null) return;

        PathSegment? onPath = _place.Segments.FirstOrDefault(s =>
            FolderPaths.Comparer.Equals(System.IO.Path.GetDirectoryName(s.Path), crumb.Place.Path));
        var flyout = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
        if (forReview)
        {
            flyout.ShouldConstrainToRootBounds = true;
            flyout.MenuFlyoutPresenterStyle = (Style)Microsoft.UI.Xaml.Markup.XamlReader.Load(
                "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"MenuFlyoutPresenter\" "
                + "BasedOn=\"{StaticResource DefaultMenuFlyoutPresenterStyle}\">"
                + "<Setter Property=\"Background\" Value=\"{ThemeResource SolidBackgroundFillColorQuarternaryBrush}\" /></Style>");
        }
        foreach (FolderEntry folder in FolderListing.Subfolders(crumb.Place.Path))
        {
            bool current = onPath is not null && FolderPaths.Comparer.Equals(onPath.Path, folder.Path);
            var item = new MenuFlyoutItem
            {
                Text = folder.Name,
                Icon = new FontIcon { Glyph = FoldersGlyphs.Folder },
                FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal,
            };
            FolderPlace target = crumb.Place.Enter(folder.Path);
            item.Click += (_, _) => NavigateRequested?.Invoke(target);
            flyout.Items.Add(item);
        }
        if (flyout.Items.Count == 0) return;
        flyout.Closed += (_, _) => _chevronListOpen = false;
        _chevronListOpen = true;
        flyout.ShowAt(button);
    }

    private void OnSegmentsModeTapped(object sender, TappedRoutedEventArgs e)
    {
        if (_place is null && !_atHome) return;
        var source = e.OriginalSource as DependencyObject;
        if (_atHome)
        {
            if (!ReferenceEquals(source, SegmentsMode) && !IsInside(source, HomeLabel) && !IsInside(source, HomeIcon)) return;
            EnterTextMode();
        }
        else if (_mode == AddressMode.Full && (ReferenceEquals(source, SegmentsMode) || IsInside(source, DrivePrefix)))
        {
            EnterTextMode();
        }
    }

    internal async Task<IReadOnlyList<string>> TypeForReviewAsync(string text)
    {
        EnterTextMode();
        PathBox.Text = text;
        await SuggestAsync(text);
        return PathBox.ItemsSource as IReadOnlyList<string> ?? [];
    }

    internal Task ChooseSuggestionForReviewAsync(string suggestion) => SubmitAsync(suggestion);

    private void EnterTextMode()
    {
        PathBox.Text = _place?.Path ?? "";
        PathBox.ItemsSource = null;
        SetMode(AddressMode.Text);
        PathBox.Focus(FocusState.Programmatic);
        DispatcherQueue.TryEnqueue(() => FindDescendant<TextBox>(PathBox)?.SelectAll());
    }

    private void LeaveTextMode() => SetMode(_atHome ? AddressMode.Short : RestMode);

    private async void OnPathTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        await SuggestAsync(sender.Text);
    }

    private async Task SuggestAsync(string text)
    {
        if (Folders is not { } folders) return;
        int request = ++_suggestionRequest;
        IReadOnlyList<string> suggestions = await Task.Run(() => AddressResolver.Suggestions(text, folders));
        if (request == _suggestionRequest) PathBox.ItemsSource = suggestions;
    }

    private async void OnPathSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        await SubmitAsync(args.ChosenSuggestion as string ?? args.QueryText);

    private async Task SubmitAsync(string text)
    {
        if (Folders is not { } folders) return;
        AddressResolution resolution = AddressResolver.Resolve(text, folders);
        if (resolution.Place is { } place)
        {
            LeaveTextMode();
            if (!place.Equals(_place)) NavigateRequested?.Invoke(place);
            return;
        }
        if (resolution.Failure == AddressFailure.Empty)
        {
            LeaveTextMode();
            return;
        }

        _dialogOpen = true;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Deckle Folders",
                Content = FoldersText.Format(
                    resolution.Failure == AddressFailure.OutsideAddedFolders ? "Address_Outside_Format" : "Address_NotFound_Format",
                    text.Trim()),
                CloseButtonText = FoldersText.Get("Common_Ok"),
                DefaultButton = ContentDialogButton.Close,
            };
            await dialog.ShowAsync();
        }
        finally
        {
            _dialogOpen = false;
        }
        PathBox.Focus(FocusState.Programmatic);
    }

    private void OnPathKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape) return;
        LeaveTextMode();
        e.Handled = true;
    }

    private void OnPathLostFocus(object sender, RoutedEventArgs e)
    {
        if (_dialogOpen) return;
        if (FocusManager.GetFocusedElement(XamlRoot) is DependencyObject focused && IsInside(focused, PathBox)) return;
        LeaveTextMode();
    }

    private static bool IsInside(DependencyObject? element, DependencyObject container)
    {
        for (DependencyObject? d = element; d is not null; d = VisualTreeHelper.GetParent(d))
            if (ReferenceEquals(d, container)) return true;
        return false;
    }

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T t) return t;
            if (FindDescendant<T>(child) is { } found) return found;
        }
        return null;
    }
}
