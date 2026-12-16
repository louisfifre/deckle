using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.App;

public sealed partial class LogWindow : Window, ILogWindowSink
{
    private int _droppedEntryCount;

    private void ReportDroppedEntries(int dropped)
    {
        _droppedEntryCount += dropped;
        DroppedEntriesInfoBar.Message = Loc.Format("LogWindow_DroppedNotice_Format", _droppedEntryCount);
        DroppedEntriesInfoBar.IsOpen = true;
    }

    private void OnDroppedEntriesSettingsClick(object sender, RoutedEventArgs e)
        => OnShowSettingsRequested?.Invoke();

    private void ResetDroppedEntries()
    {
        _droppedEntryCount = 0;
        DroppedEntriesInfoBar.IsOpen = false;
    }
}
