using System.Globalization;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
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

    private void OnHistoryKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape) return;
        e.Handled = true;
        HideHistory();
    }

    public void ShowHistory() => HistoryFlyout.ShowAt(DownloadsButton);

    public void HideHistory() => HistoryFlyout.Hide();
}
