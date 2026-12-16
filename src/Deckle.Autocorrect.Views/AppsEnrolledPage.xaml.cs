using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Autocorrect.Views;

public sealed partial class AppsEnrolledPage : Page
{
    public AppsEnrolledViewModel ViewModel { get; } = new();

    private readonly string _appsCaption;

    public AppsEnrolledPage()
    {
        InitializeComponent();
        _appsCaption = AppsSection.Caption;
        NavigationCacheMode = NavigationCacheMode.Required;

        ViewModel.Apps.CollectionChanged += OnAppsChanged;
        RefreshAppsVisibility();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.Load();
        RefreshAppsVisibility();
    }

    private void OnAppsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RefreshAppsVisibility();

    private void RefreshAppsVisibility()
    {
        bool enabled = ViewModel.Enabled;
        AppsSection.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        DisabledNotice.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;

        bool any = ViewModel.Apps.Count > 0;
        AppsList.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        AppsSection.Caption = any ? _appsCaption : string.Empty;
    }
}
