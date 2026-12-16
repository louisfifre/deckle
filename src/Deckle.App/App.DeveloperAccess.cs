using Deckle.Catalog;
using Deckle.Settings;
using Deckle.Shell;
using Deckle.Shell.TrayMenu;
using Deckle.Localization;

namespace Deckle.App;

public partial class App
{
    private static bool DeveloperModeEnabled
        => SettingsService.Instance.Current.Developer.DeveloperMode;

    private IReadOnlyList<TrayMenuEntry> ComposeDeveloperTray()
        => TrayDeveloperMenu.Compose(
            key => Loc.Get(key),
            () => CaptureInterfaceFromTray(),
            () => ShowLogWindowLazy(),
            () => RestartAppFromTray());

    private void ShowRightClickTray()
    {
        if (DeveloperModeEnabled)
            _trayDeveloperMenu?.Show();
        else
            ShowTrayActions();
    }
}
