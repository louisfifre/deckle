using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Catalog;
using Deckle.Input.Trackpad;
using Deckle.Localization;

namespace Deckle.Input.Trackpad;

public sealed partial class TrackpadPage : Page
{
    public TrackpadViewModel ViewModel { get; } = new();

    private SettingsComposer? _enabledComposer;
    private SettingsComposer? _dragComposer;

    public TrackpadPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
        Header.ResetDetail = Loc.Get("SettingsPageHeader_ResetKeepsSwitch");
        ComposeSettings();
        RefreshGesturesLabel();
    }

    private void ComposeSettings()
    {
        _enabledComposer = new SettingsComposer(EnabledHost, ViewModel);
        _enabledComposer.Compose(ViewModel.TrackpadEnabledSettingsManifest);

        _dragComposer = new SettingsComposer(DragHost, ViewModel);
        _dragComposer.Compose(ViewModel.TrackpadDragSettingsManifest);

        _enabledComposer.DirtyChanged += (_, _) => GateResetAll();
        _dragComposer.DirtyChanged += (_, _) => GateResetAll();
        ViewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(TrackpadViewModel.Enabled)) SyncSectionVisibility();
        };
        SyncSectionVisibility();
        GateResetAll();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.Load();
        RefreshGesturesLabel();
        SyncSectionVisibility();
        GateResetAll();
    }

    private void SyncSectionVisibility() =>
        DragSection.Visibility = ViewModel.Enabled ? Visibility.Visible : Visibility.Collapsed;

    private void GateResetAll()
    {
        Header.IsResetAllEnabled = _dragComposer?.IsDirty() ?? false;
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        _dragComposer?.ResetAll();
    }

    private void RefreshGesturesLabel()
    {
        bool neutralized = SafeAreNeutralized();
        bool hasBackup   = SafeHasBackup();

        WindowsSection.Visibility = neutralized && !hasBackup ? Visibility.Collapsed : Visibility.Visible;

        if (!neutralized)
        {
            GesturesButtonLabel.Text = Loc.Get("TrackpadPage_GesturesButton_Neutralize");
            GesturesButton.IsEnabled = true;
        }
        else if (hasBackup)
        {
            GesturesButtonLabel.Text = Loc.Get("TrackpadPage_GesturesButton_Restore");
            GesturesButton.IsEnabled = true;
        }
    }

    private void GesturesButton_Click(object sender, RoutedEventArgs e)
    {
        GesturesButton.IsEnabled = false;
        try
        {
            if (!SafeAreNeutralized())
            {
                WindowsGestureNeutralizer.TryNeutralize();
            }
            else if (SafeHasBackup())
            {
                WindowsGestureNeutralizer.TryRestore();
            }
        }
        catch (Exception ex)
        {
            DeckleTrackpadSource.Log.ActFailed("gestures", ExceptionTypeName.Of(ex), ex.Message);
        }
        finally
        {
            RefreshGesturesLabel();
        }
    }

    private static bool SafeAreNeutralized()
    {
        try { return WindowsGestureNeutralizer.AreNeutralized(); }
        catch (Exception ex)
        {
            DeckleTrackpadSource.Log.GestureStateUnreadable(
                "are_neutralized", ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    private static bool SafeHasBackup()
    {
        try { return WindowsGestureNeutralizer.HasBackup(); }
        catch (Exception ex)
        {
            DeckleTrackpadSource.Log.GestureStateUnreadable(
                "has_backup", ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }
}
