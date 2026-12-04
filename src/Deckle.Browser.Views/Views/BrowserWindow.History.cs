using System.Globalization;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Browser.Views;

// ─── Browser window: the history flyout ──────────────────────────────────────
//
// Ctrl+H shows the pages visited, newest first, grouped by local day
// (HistoryGroups, the domain's). The flyout is built as the downloads one is
// and anchored at the same button. The rows are one flat list (a day's heading,
// then its pages) so the ListView virtualizes it. A click on a page goes there
// in the shown tab, or in a new tab when none is shown, and closes the flyout.
// Escape closes it. Nothing a row shows enters the log: the gestures are names.
public sealed partial class BrowserWindow
{
    // Whether the page had the keyboard focus when the flyout opened: it gets it back on close.
    private bool _historyTookPageFocus;

    private void OnHistoryClosed(object sender, object e)
    {
        if (!_historyTookPageFocus) return;
        _historyTookPageFocus = false;
        _shown?.View?.Focus(FocusState.Programmatic);
    }

    private void OnHistoryOpening(object sender, object e)
    {
        using var gesture = new GestureScope(BrowserGesture.HistoryOpen);
        _historyTookPageFocus = _shown?.View is { FocusState: not FocusState.Unfocused };
        IReadOnlyList<HistoryGroup> groups = HistoryGroups.Group(_history.Entries, DateTimeOffset.UtcNow, TimeZoneInfo.Local);
        List<HistoryLine> lines = [];
        foreach (HistoryGroup group in groups)
        {
            lines.Add(HistoryLine.Header(group.Kind switch
            {
                HistoryDayKind.Today => BrowserText.Get("History_Today"),
                HistoryDayKind.Yesterday => BrowserText.Get("History_Yesterday"),
                _ => group.Day.ToString("D", CultureInfo.CurrentCulture),
            }));
            foreach (HistoryEntry entry in group.Entries)
                lines.Add(HistoryLine.Page(entry, SiteName.Display(new Uri(entry.Url)), _isPrivate ? null : FaviconPath(entry.Url)));
        }
        HistoryEmpty.Visibility = lines.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryList.Visibility = lines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        HistoryList.ItemsSource = lines;
    }

    private void OnHistoryItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is HistoryLine { IsHeader: false } line) OpenHistoryLine(line);
    }

    private void OpenHistoryLine(HistoryLine line)
    {
        using var gesture = new GestureScope(BrowserGesture.HistoryChosen);
        HideHistory();
        if (_shown is null) AddTab(line.Url);
        else if (ShownCore is { } core) core.Navigate(line.Url);
        else _shown.Item.Url = line.Url;
    }

    // Escape in the list closes the flyout; the flyout also light-dismisses on it.
    private void OnHistoryKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape) return;
        e.Handled = true;
        HideHistory();
    }

    /// <summary>Opens the history flyout, anchored where the downloads one is.</summary>
    public void ShowHistory() => HistoryFlyout.ShowAt(DownloadsButton);

    /// <summary>Closes the history flyout.</summary>
    public void HideHistory() => HistoryFlyout.Hide();
}
