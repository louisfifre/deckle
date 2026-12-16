using Deckle.Shell.Taskbar;

namespace Deckle.App;

public partial class App
{
    private WindowsKeyTaskbarFocus? _windowsKeyFocus;

    private void InitializeTaskbarWindowsKey()
    {
        if (IsSelfCheckMode(Environment.GetCommandLineArgs())) return;
        if (_keyboardMouseHost is null) return;

        _windowsKeyFocus = new WindowsKeyTaskbarFocus(_keyboardMouseHost, new WindowsKeyInjector());

        TaskbarSettingsService.Instance.Changed += ReconcileWindowsKeyFocus;
        ReconcileWindowsKeyFocus();
    }

    private void ReconcileWindowsKeyFocus() =>
        _windowsKeyFocus?.Reconcile(TaskbarSettingsService.Instance.Current.WindowsKeyShowsTaskbar);

    private void ShutdownTaskbarWindowsKey()
    {
        TaskbarSettingsService.Instance.Changed -= ReconcileWindowsKeyFocus;
        _windowsKeyFocus?.Dispose();
    }
}
