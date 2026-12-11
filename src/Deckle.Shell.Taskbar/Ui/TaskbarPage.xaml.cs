using Deckle.Catalog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Shell.Taskbar;

public sealed partial class TaskbarPage : Page
{
    public TaskbarViewModel ViewModel { get; } = new();

    private readonly SettingsComposer[] _composers;

    public TaskbarPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        _composers =
        [
            Compose(BarHost,   ViewModel.BarManifest),
            Compose(TrayHost,  ViewModel.TrayManifest),
            Compose(StartHost, ViewModel.StartManifest),
        ];

        GateResetAll();

        if (ViewModel.UnsupportedMessage is { } unsupported)
        {
            UnsupportedNotice.Message = unsupported;
            UnsupportedNotice.IsOpen = true;
        }

        Loaded   += (_, _) => ViewModel.AttachStatus(DispatcherQueue);
        Unloaded += (_, _) => ViewModel.DetachStatus();
    }

    private SettingsComposer Compose(Panel host, IReadOnlyList<SettingDescriptor> manifest)
    {
        var composer = new SettingsComposer(host, ViewModel);
        composer.Compose(manifest);
        composer.DirtyChanged += (_, _) => GateResetAll();
        return composer;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.Load();
        GateResetAll();
    }

    private void GateResetAll()
    {
        if (_composers is null) return;
        Header.IsResetAllEnabled = _composers.Any(composer => composer.IsDirty());
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (SettingsComposer composer in _composers) composer.ResetAll();
    }
}