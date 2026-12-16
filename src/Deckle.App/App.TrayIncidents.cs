using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Shell.TrayMenu;
using Deckle.Localization;

namespace Deckle.App;

public partial class App
{
    private IReadOnlyList<TrayMenuEntry> _trayActionsBase = [];

    private bool _trayIncidentLinesStale;

    private void InitializeTrayIncidents(IReadOnlyList<TrayMenuEntry> trayActionsBase)
    {
        _trayActionsBase = trayActionsBase;
        TrayIncidentLines.DeclareAll(UserIncidentRegistry.Instance);
        UserIncidentRegistry.Instance.Changed += OnUserIncidentsChanged;
        ApplyUserIncidents();
    }

    private void OnUserIncidentsChanged()
        => _hudWindow?.DispatcherQueue.TryEnqueueOrLog(
            ApplyUserIncidents, "TRAY", "user incident change");

    private void ApplyUserIncidents()
    {
        IReadOnlyList<TrayIncidentLines.Line> lines =
            TrayIncidentLines.Fold(UserIncidentRegistry.Instance.Snapshot());
        _tray?.SetIncidentIndicator(lines.Count > 0);
        _trayIncidentLinesStale = true;
    }

    private void ShowTrayActions()
    {
        if (_trayActions is null) return;
        if (_trayIncidentLinesStale)
        {
            _trayIncidentLinesStale = false;
            _trayActions.Entries = ComposeTrayActions();
        }
        _trayActions.Show();
    }

    private IReadOnlyList<TrayMenuEntry> ComposeTrayActions()
    {
        var lines = new List<TrayMenuEntry>();
        foreach (TrayIncidentLines.Line line in
                 TrayIncidentLines.Fold(UserIncidentRegistry.Instance.Snapshot()))
        {
            string module = line.Module;
            string pageTag = line.PageTag;
            lines.Add(new TrayMenuCommand(
                "incident-" + module,
                () => Loc.Format("TrayMenu_Incident_Format", TrayIncidentLines.LabelOf(module)),
                () => ShowSettingsWindowLazy(pageTag)));
        }
        return TrayIncidentLines.Compose(lines, _trayActionsBase);
    }
}
