using Deckle.Orchestration;

namespace Deckle.App;

public partial class App
{
    private OrchestrationRuntime? _orchestration;
    private WatcherForegroundMonitor? _orchestrationForeground;

    private void InitializeOrchestration()
    {
        _orchestrationForeground = new WatcherForegroundMonitor(_foregroundWatcher!);
        var runtime = new OrchestrationRuntime(
            OrchestrationSettingsService.Instance,
            _orchestrationForeground,
            new WmiProcessStartSource(),
            new ProcessExitWatch(),
            effects: [new HdrRuleEffect()]);
        _orchestration = runtime;

        OrchestrationRuntime.StatusProvider = () => runtime.Status;
        OrchestrationRuntime.OpenGeneralSettings =
            () => ShowSettingsWindowLazy("Deckle.Settings.GeneralPage");
        runtime.Start();
    }

    private void ShutdownOrchestration()
    {
        if (_orchestration is null) return;

        OrchestrationRuntime.StatusProvider = null;
        OrchestrationRuntime.OpenGeneralSettings = null;
        _orchestration?.Dispose();
        _orchestration = null;
        _orchestrationForeground?.Dispose();
        _orchestrationForeground = null;
        OrchestrationSettingsService.Instance.Flush();
    }
}
