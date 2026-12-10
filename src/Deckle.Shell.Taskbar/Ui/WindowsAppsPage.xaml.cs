using Deckle.Catalog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Shell.Taskbar;

// The Windows apps page. Same code-behind shape as TaskbarPage: one composer,
// Reset all gated on it being dirty.
public sealed partial class WindowsAppsPage : Page
{
    public WindowsAppsViewModel ViewModel { get; } = new();

    private readonly SettingsComposer _composer;

    public WindowsAppsPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        _composer = new SettingsComposer(CardsHost, ViewModel);
        _composer.Compose(ViewModel.Manifest);
        _composer.DirtyChanged += (_, _) => GateResetAll();
        GateResetAll();

        if (ViewModel.UnsupportedMessage is { } unsupported)
        {
            UnsupportedNotice.Message = unsupported;
            UnsupportedNotice.IsOpen = true;
        }

        // The customizer outlives this page; follow it only while the page is in
        // a live tree, so a closed Settings window leaves no subscriber.
        Loaded   += (_, _) => ViewModel.AttachStatus(DispatcherQueue);
        Unloaded += (_, _) => ViewModel.DetachStatus();
    }

    // The page is cached; the settings file may change meanwhile (a restore,
    // another writer), so each visit re-reads it.
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.Load();
        GateResetAll();
    }

    // Reset all is active only while a value differs from its default.
    private void GateResetAll() => Header.IsResetAllEnabled = _composer.IsDirty();

    // The header asks before firing (generic wording: nothing user-authored is
    // lost here).
    private void ResetAll_Click(object sender, RoutedEventArgs e) => _composer.ResetAll();
}
