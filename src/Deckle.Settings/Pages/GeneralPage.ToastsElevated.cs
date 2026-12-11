using Microsoft.UI.Xaml;
using Deckle.Diagnostics;
using Deckle.Shell;

namespace Deckle.Settings;

public sealed partial class GeneralPage
{
    private void WireToastsElevatedInfoBar()
    {
        Loaded += (_, _) =>
        {
            UserIncidentRegistry.Instance.Changed += OnUserIncidentsChanged;
            RefreshToastsElevatedInfoBar();
        };
        Unloaded += (_, _) => UserIncidentRegistry.Instance.Changed -= OnUserIncidentsChanged;
    }

    private void OnUserIncidentsChanged()
        => DispatcherQueue.TryEnqueueOrLog(
            RefreshToastsElevatedInfoBar, "SETTINGS", "elevated notifications bar");

    private void RefreshToastsElevatedInfoBar()
        => ToastsElevatedInfoBar.IsOpen =
            UserIncidentRegistry.Instance.IsOpen(UserIncidents.ToastsElevated);
}
