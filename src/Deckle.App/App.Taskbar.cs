using Deckle.Diagnostics;
using Deckle.Shell.Taskbar;

namespace Deckle.App;

public partial class App
{
    private const string TrayTriggerStartup = "startup";
    private const string TrayTriggerSetting = "setting";
    private const string TrayTriggerExplorerRestart = "explorer_restart";

    private readonly object _taskbarGate = new();
    private TrayIconPromoter? _trayPromoter;
    private bool? _trayWanted;

    private TaskbarCustomizer? _taskbarCustomizer;

    private void InitializeTaskbar()
    {
        if (IsSelfCheckMode(Environment.GetCommandLineArgs())) return;

        _trayPromoter = TrayIconPromoter.Instance;
        _taskbarCustomizer = TaskbarCustomizer.Instance;

        TaskbarSettingsService.Instance.Changed += ReconcileTaskbarTraySetting;
        TaskbarSettingsService.Instance.Changed += ReconcileTaskbarCustomization;
        ReconcileTaskbarTray(TrayTriggerStartup);
        _taskbarCustomizer.Reconcile(TrayTriggerStartup);
    }

    private void ReconcileTaskbarCustomization() => _taskbarCustomizer?.Reconcile(TrayTriggerSetting);
    private void ReconcileTaskbarTraySetting() => ReconcileTaskbarTray(TrayTriggerSetting);

    private void ReconcileTaskbarTray(string trigger)
    {
        if (_trayPromoter is not { } promoter) return;

        lock (_taskbarGate)
        {
            bool wanted = TaskbarSettingsService.Instance.Current.ShowAllTrayIcons;
            if (_trayWanted == wanted) return;
            _trayWanted = wanted;

            if (wanted) promoter.Apply(trigger);
            else promoter.Restore();
        }
    }

    private void ReapplyTaskbarTrayAfterExplorerRestart()
    {
        try
        {
            if (_trayPromoter is not { } promoter) return;

            lock (_taskbarGate)
            {
                if (_trayWanted == true) promoter.Apply(TrayTriggerExplorerRestart);
            }
        }
        catch (Exception ex)
        {
            DeckleShellTaskbarSource.Log.ExplorerRestartReapplyFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private void ShutdownTaskbar()
    {
        TaskbarSettingsService.Instance.Changed -= ReconcileTaskbarTraySetting;
        TaskbarSettingsService.Instance.Changed -= ReconcileTaskbarCustomization;
        TaskbarSettingsService.Instance.Flush();
        _trayPromoter?.Dispose();

        if (_taskbarCustomizer is { } customizer)
            Task.Run(customizer.ShutdownAsync).Wait(TimeSpan.FromSeconds(15));
    }
}
