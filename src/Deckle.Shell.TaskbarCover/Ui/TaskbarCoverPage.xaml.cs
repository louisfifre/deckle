using Deckle.Catalog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Localization;

namespace Deckle.Shell.TaskbarCover;

public sealed partial class TaskbarCoverPage : Page
{
    public TaskbarCoverViewModel ViewModel { get; } = new();

    private readonly SettingsComposer _switchComposer;
    private readonly SettingsComposer _revealComposer;

    public TaskbarCoverPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
        Header.ResetDetail = Loc.Get("SettingsPageHeader_ResetKeepsSwitch");
        _switchComposer = new SettingsComposer(SwitchHost, ViewModel);
        _switchComposer.Compose(ViewModel.SwitchManifest);
        _revealComposer = new SettingsComposer(RevealHost, ViewModel);
        _revealComposer.Compose(ViewModel.RevealManifest);

        _switchComposer.DirtyChanged += (_, _) => GateResetAll();
        _revealComposer.DirtyChanged += (_, _) => GateResetAll();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(TaskbarCoverViewModel.Enabled)) SyncSectionVisibility();
            else if (args.PropertyName == nameof(TaskbarCoverViewModel.ApproachDistanceDip))
                Preview.ApproachDistanceDip = ViewModel.ApproachDistanceDip;
        };
        ViewModel.ApproachDistancePreviewed += dip => Preview.ApproachDistanceDip = dip;
        Preview.ApproachDistanceDip = ViewModel.ApproachDistanceDip;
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

    private void SyncSectionVisibility()
    {
        bool shown = ViewModel.Enabled;
        RevealSection.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (shown)
        {
            Preview.ApproachDistanceDip = ViewModel.ApproachDistanceDip;
            Preview.Refresh();
        }
    }

    private void GateResetAll()
    {
        Header.IsResetAllEnabled = _revealComposer.IsDirty();
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        _revealComposer.ResetAll();
    }
}
