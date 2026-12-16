using Deckle.Catalog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Localization;

namespace Deckle.Input.PrecisionScroll;

public sealed partial class PrecisionScrollPage : Page
{
    public PrecisionScrollViewModel ViewModel { get; } = new();

    private readonly SettingsComposer _switchComposer;
    private readonly SettingsComposer _scrollingComposer;

    public PrecisionScrollPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
        Header.ResetDetail = Loc.Get("SettingsPageHeader_ResetKeepsSwitch");
        _switchComposer = new SettingsComposer(SwitchHost, ViewModel);
        _switchComposer.Compose(ViewModel.SwitchManifest);
        _scrollingComposer = new SettingsComposer(ScrollingHost, ViewModel);
        _scrollingComposer.Compose(ViewModel.ScrollingManifest);

        _switchComposer.DirtyChanged += (_, _) => GateResetAll();
        _scrollingComposer.DirtyChanged += (_, _) => GateResetAll();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PrecisionScrollViewModel.Enabled)) SyncSectionVisibility();
        };
        SyncSectionVisibility();
        GateResetAll();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.Load();
        SyncSectionVisibility();
        GateResetAll();
    }

    private void SyncSectionVisibility() =>
        ScrollingSection.Visibility = ViewModel.Enabled ? Visibility.Visible : Visibility.Collapsed;

    private void GateResetAll()
    {
        Header.IsResetAllEnabled = _scrollingComposer.IsDirty();
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        _scrollingComposer.ResetAll();
    }
}
