using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    public IReadOnlyList<string> SuggestionTitlesForReview =>
        AddressBox.ItemsSource is IEnumerable<SuggestionLine> lines ? [.. lines.Select(l => l.Title)] : [];

    public IReadOnlyList<string> SuggestionDomainsForReview =>
        AddressBox.ItemsSource is IEnumerable<SuggestionLine> lines ? [.. lines.Select(l => l.Domain)] : [];

    public IReadOnlyList<string> SuggestForReview(string typed) =>
        [.. _history.Suggest(typed).Select(s => s.Title.Length > 0 ? s.Title : s.Domain)];

    public long RequestsSeenForReview => BrowserActivity.RequestsTotal;

    public void SaveHistoryForReview() => SaveHistory();

    public string HistoryPathForReview => _historyPath;

    public int HistoryCountForReview => _history.Count;

    public async Task<string?> ChooseSuggestionForReviewAsync(int index)
    {
        if (AddressBox.ItemsSource is not IEnumerable<SuggestionLine> lines || lines.ElementAtOrDefault(index) is not { } line) return null;
        AddressBox.IsSuggestionListOpen = true;
        ListViewItem? container = null;
        for (int waited = 0; waited < 2000 && container is null; waited += 50)
        {
            await Task.Delay(50);
            foreach (Microsoft.UI.Xaml.Controls.Primitives.Popup popup in OpenPopups())
            {
                ListView? list = FindAll<ListView>(popup.Child).FirstOrDefault();
                container = list?.ContainerFromIndex(index) as ListViewItem;
                if (container is not null) break;
            }
        }
        await Task.Delay(100);

        if (container is not null && PeerOf(container)?.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke)
        {
            invoke.Invoke();
            return "the list line's own invoke";
        }
        CommitAddress(line);
        return container is null
            ? "handler (the list drew no line to press)"
            : "handler (the list line offers no invoke)";
    }

    public async Task<string> CallDevToolsForReviewAsync(string method, string parametersJson)
    {
        PanelItem panel = _shown ?? throw new InvalidOperationException("No page is shown.");
        await panel.Loaded.Task;
        return await panel.View!.CoreWebView2.CallDevToolsProtocolMethodAsync(method, parametersJson);
    }

    public void FocusPageForReview() => _shown?.View?.Focus(FocusState.Programmatic);

    public bool? EngineShortcutsOnForReview => ShownCore?.Settings.AreBrowserAcceleratorKeysEnabled;

    public int ZoomKeyWindowsForReview => EngineZoomKeys.HookedCount;

    public void OpenFindForReview() => OpenFind();

    public bool FindBarShownForReview => FindBar.Visibility == Visibility.Visible;

    public void TypeFindForReview(string text) => FindBox.Text = text;

    public int FindMatchesForReview => _findMatches;

    public string FindTextForReview => FindBox.Text;

    public int FindActiveForReview => _findActive;

    public string FindCountTextForReview => FindCountText.Text;

    public bool ClickFindNextForReview() => InvokeByAutomation(FindNextButton);

    public bool ClickFindPreviousForReview() => InvokeByAutomation(FindPreviousButton);

    public bool ClickFindCloseForReview() => InvokeByAutomation(FindCloseButton);

    public void RunShortcutForReview(ShortcutCommand command) => RunShortcut(command);

    public bool AddressFocusedForReview => AddressFocused;

    public string FocusedPaneForReview => FocusedPane() switch
    {
        Pane.Address => "address",
        Pane.Tabs => "tabs",
        Pane.Page => "page",
        _ => "none",
    };

    public void ShowDownloadsForReview()
    {
        DownloadsFlyout.ShouldConstrainToRootBounds = true;
        RunShortcut(ShortcutCommand.ShowDownloads);
    }

    public void ShowHistoryForReview()
    {
        HistoryFlyout.ShouldConstrainToRootBounds = true;
        RunShortcut(ShortcutCommand.ShowHistory);
    }

    public string NewestHistoryTitleForReview =>
        HistoryGroups.Group(_history.Entries, DateTimeOffset.UtcNow, TimeZoneInfo.Local).FirstOrDefault()?.Entries[0].Title ?? "";

    public bool HistoryFlyoutOpenForReview => HistoryFlyout.IsOpen;

    public IReadOnlyList<string> HistoryRowsForReview =>
        HistoryList.ItemsSource is IEnumerable<HistoryLine> rows
            ? [.. rows.Select(r => r.IsHeader ? r.Title : $"{r.Title} | {r.Domain}")]
            : [];

    public bool HistoryEmptyShownForReview => HistoryEmpty.Visibility == Visibility.Visible;

    public void PressEscapeInHistoryForReview() => HideHistory();

    public void AddBookmarkForReview() => RunShortcut(ShortcutCommand.AddBookmark);

    public bool BookmarkConfirmationOpenForReview => BookmarkFlyout.IsOpen;

    public int BookmarkConfirmationsClosedForReview => _confirmationsClosed;

    public string BookmarkConfirmationTextForReview => BookmarkStatus.Text;

    public string BookmarkConfirmationNameForReview => BookmarkNameBox.Text;

    public void RenameInConfirmationForReview(string name)
    {
        BookmarkNameBox.Text = name;
        HideBookmarkConfirmation();
    }

    public void RemoveInConfirmationForReview() => RemoveConfirmed();

    public string BookmarksPathForReview => _bookmarksPath;

    public int BookmarksCountForReview => _bookmarks.Count;

    public void ShowBookmarksForReview()
    {
        BookmarksFlyout.ShouldConstrainToRootBounds = true;
        RunShortcut(ShortcutCommand.ShowBookmarks);
    }

    public bool BookmarksFlyoutOpenForReview => BookmarksFlyout.IsOpen;

    public IReadOnlyList<string> BookmarkRowsForReview => [.. _bookmarkLines.Select(l => $"{l.Title} | {l.Domain}")];

    public bool BookmarksEmptyShownForReview => BookmarksEmpty.Visibility == Visibility.Visible;

    public string BookmarksEmptyTextForReview => BookmarksEmpty.Text;

    public void RenameBookmarkLineForReview(int index, string name)
    {
        BookmarkLine line = _bookmarkLines[index];
        BeginRenameLine(line);
        CommitRenameLine(line, name);
    }

    public void RemoveBookmarkLineForReview(int index) => RemoveBookmarkLine(_bookmarkLines[index]);

    public void PressEscapeInBookmarksForReview() => HideBookmarks();

    public IReadOnlyList<Guid> PanelOrderForReview => [.. _pinnedItems.Select(p => p.Item.Id), .. _tabItems.Select(p => p.Item.Id)];

    public bool MediaCardShownForReview => MediaCard.Visibility == Visibility.Visible;

    public double MediaCardHeightForReview => MediaCard.ActualHeight;

    public string MediaTitleForReview => _mediaShownTitle;

    public string MediaArtistForReview => _mediaShownArtist;

    public IReadOnlyList<string> MediaCardTextsForReview => [.. FindAll<TextBlock>(MediaCard).Select(t => t.Text),
         Microsoft.UI.Xaml.Controls.ToolTipService.GetToolTip(MediaTitleButton) as string ?? ""];

    public IReadOnlyList<string> PanelLabelsForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
            ? [panel.Tooltip, PanelSiteLabel(panel)]
            : [];

    public bool MediaPausedForReview => _mediaLast?.Paused ?? true;

    public bool MediaReadForReview => _mediaLast is not null;

    public bool MediaMutedForReview => _mediaItem?.View?.CoreWebView2?.IsMuted ?? false;

    public async Task<string> ExecuteScriptForReviewAsync(Guid id, string script)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View?.CoreWebView2 is not { } core) return "";
        return await core.ExecuteScriptAsync(script);
    }

    public bool IsPlayingForReview(Guid id) => _byId.TryGetValue(id, out PanelItem? panel) && panel.IsPlaying;

    public Guid? MediaItemForReview => _mediaItem?.Item.Id;

    public bool SeekMediaForReview(double fraction)
    {
        if (MediaSeekSlider.Visibility != Visibility.Visible) return false;
        MediaSeekSlider.Value = MediaSeekSlider.Maximum * fraction;
        return true;
    }

    public bool MediaSeekShownForReview => MediaSeekSlider.Visibility == Visibility.Visible;

    public bool MediaNextEnabledForReview => MediaNextButton.IsEnabled;

    public bool MediaPipEnabledForReview => MediaPipButton.IsEnabled;

    public bool ClickMediaPlayPauseForReview() => InvokeByAutomation(MediaPlayPauseButton);

    public bool ClickMediaMuteForReview() => InvokeByAutomation(MediaMuteButton);

    public bool ClickMediaCloseForReview() => InvokeByAutomation(MediaCloseButton);

    public bool MediaRailShownForReview => MediaRailButton.Visibility == Visibility.Visible;

    public string MediaRailTipForReview => Microsoft.UI.Xaml.Controls.ToolTipService.GetToolTip(MediaRailButton) as string ?? "";

    public bool ClickMediaRailForReview() => MediaRailShownForReview && InvokeByAutomation(MediaRailButton);

    public bool ClickMediaTitleForReview() => InvokeByAutomation(MediaTitleButton);

    public bool ClickMediaPreviousForReview() => InvokeByAutomation(MediaPreviousButton);

    public bool ClickMediaNextForReview() => InvokeByAutomation(MediaNextButton);

    public bool ClickMediaPipForReview() => InvokeByAutomation(MediaPipButton);
}
