using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Browser.Views;

// ─── Browser window: what the comfort's walk presses and reads ───────────────
//
// As BrowserWindow.Gestures: a button is invoked through its own automation
// peer, a text box takes its text (its peer offers no value pattern); what no
// peer can do is said at the method. Keys are never sent: the window is shown
// with WS_EX_NOACTIVATE and never takes the keyboard, and a key sent to the
// system would reach whatever the maintainer is typing into.
public sealed partial class BrowserWindow
{
    // ── Suggestions ──────────────────────────────────────────────────────

    /// <summary>The titles the address field's list shows now, as the list holds them.</summary>
    public IReadOnlyList<string> SuggestionTitlesForReview =>
        AddressBox.ItemsSource is IEnumerable<SuggestionLine> lines ? [.. lines.Select(l => l.Title)] : [];

    /// <summary>The domains the address field's list shows now.</summary>
    public IReadOnlyList<string> SuggestionDomainsForReview =>
        AddressBox.ItemsSource is IEnumerable<SuggestionLine> lines ? [.. lines.Select(l => l.Domain)] : [];

    /// <summary>The suggestion source the field's typing calls, with a text: the titles it returns.
    /// Nothing is requested from the network for it, which the walk reads from the request count.</summary>
    public IReadOnlyList<string> SuggestForReview(string typed) =>
        [.. _history.Suggest(typed).Select(s => s.Title.Length > 0 ? s.Title : s.Domain)];

    /// <summary>How many web requests the pages made since the process began (any page of any window).</summary>

    public long RequestsSeenForReview => BrowserActivity.RequestsTotal;

    /// <summary>Writes the history file now (the window writes it 2 s after a change).</summary>
    public void SaveHistoryForReview() => SaveHistory();

    /// <summary>The history file this window reads and writes.</summary>
    public string HistoryPathForReview => _historyPath;

    /// <summary>How many pages the history holds.</summary>
    public int HistoryCountForReview => _history.Count;

    /// <summary>Opens the list under the field, finds the line of the suggestion and presses it through its own
    /// peer when the line offers an invoke; otherwise the field's own query-submitted handler is run with the
    /// suggestion, as a click on a line ends in. Returns how it was pressed, or null when there is no such line.</summary>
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

    /// <summary>Calls a DevTools protocol method on the shown page and returns its JSON result: what the walk
    /// uses to start sound the way a click would (userGesture), which no key or pointer can do here.</summary>
    public async Task<string> CallDevToolsForReviewAsync(string method, string parametersJson)
    {
        PanelItem panel = _shown ?? throw new InvalidOperationException("No page is shown.");
        await panel.Loaded.Task;
        return await panel.View!.CoreWebView2.CallDevToolsProtocolMethodAsync(method, parametersJson);
    }

    // ── Zoom keys ───────────────────────────────────────────────────────

    /// <summary>Gives the shown page the keyboard focus, as a click in it does.</summary>
    public void FocusPageForReview() => _shown?.View?.Focus(FocusState.Programmatic);

    /// <summary>Whether the engine's own shortcuts are on for the shown page: off, except while a zoom key
    /// passes (EngineZoomKeys).</summary>
    public bool? EngineShortcutsOnForReview => ShownCore?.Settings.AreBrowserAcceleratorKeysEnabled;

    /// <summary>How many engine input windows carry the zoom keys.</summary>
    public int ZoomKeyWindowsForReview => EngineZoomKeys.HookedCount;

    // ── Find ─────────────────────────────────────────────────────────────

    /// <summary>What Ctrl+F runs: the bar opens. Not a key.</summary>
    public void OpenFindForReview() => OpenFind();

    public bool FindBarShownForReview => FindBar.Visibility == Visibility.Visible;

    /// <summary>The bar's text box takes the text, as typing sets it; the search follows as typing makes it.</summary>
    public void TypeFindForReview(string text) => FindBox.Text = text;

    public int FindMatchesForReview => _findMatches;

    /// <summary>The text in the find box, as typing in the page left it.</summary>
    public string FindTextForReview => FindBox.Text;

    public int FindActiveForReview => _findActive;

    public string FindCountTextForReview => FindCountText.Text;

    public bool ClickFindNextForReview() => InvokeByAutomation(FindNextButton);

    public bool ClickFindPreviousForReview() => InvokeByAutomation(FindPreviousButton);

    public bool ClickFindCloseForReview() => InvokeByAutomation(FindCloseButton);

    // ── Shortcuts ────────────────────────────────────────────────────────

    /// <summary>Runs a shortcut's command as its keys would. Not a key.</summary>
    public void RunShortcutForReview(ShortcutCommand command) => RunShortcut(command);

    public bool AddressFocusedForReview => AddressFocused;

    /// <summary>The pane that holds the focus: "address", "tabs", "page", or "none" (a button of the panel).</summary>
    public string FocusedPaneForReview => FocusedPane() switch
    {
        Pane.Address => "address",
        Pane.Tabs => "tabs",
        Pane.Page => "page",
        _ => "none",
    };

    /// <summary>The downloads shortcut, with the flyout kept inside the window as a click's is.</summary>
    public void ShowDownloadsForReview()
    {
        DownloadsFlyout.ShouldConstrainToRootBounds = true;
        RunShortcut(ShortcutCommand.ShowDownloads);
    }

    /// <summary>The history shortcut, with the flyout kept inside the window as a click's is.</summary>
    public void ShowHistoryForReview()
    {
        HistoryFlyout.ShouldConstrainToRootBounds = true;
        RunShortcut(ShortcutCommand.ShowHistory);
    }

    /// <summary>The title of the most recently visited page of the history.</summary>
    public string NewestHistoryTitleForReview =>
        HistoryGroups.Group(_history.Entries, DateTimeOffset.UtcNow, TimeZoneInfo.Local).FirstOrDefault()?.Entries[0].Title ?? "";

    public bool HistoryFlyoutOpenForReview => HistoryFlyout.IsOpen;

    /// <summary>The history list's rows as shown: a heading is its text, a page is "title | domain".</summary>
    public IReadOnlyList<string> HistoryRowsForReview =>
        HistoryList.ItemsSource is IEnumerable<HistoryLine> rows
            ? [.. rows.Select(r => r.IsHeader ? r.Title : $"{r.Title} | {r.Domain}")]
            : [];

    public bool HistoryEmptyShownForReview => HistoryEmpty.Visibility == Visibility.Visible;

    /// <summary>Escape in the history list. Not a key: the handler's own close.</summary>
    public void PressEscapeInHistoryForReview() => HideHistory();

    // ── Bookmarks ────────────────────────────────────────────────────────

    /// <summary>Ctrl+D's path, with the confirmation kept inside the window.</summary>
    public void AddBookmarkForReview() => RunShortcut(ShortcutCommand.AddBookmark);

    public bool BookmarkConfirmationOpenForReview => BookmarkFlyout.IsOpen;

    /// <summary>How many times the confirmation has finished closing (its Closed event), which comes after IsOpen is false.</summary>
    public int BookmarkConfirmationsClosedForReview => _confirmationsClosed;

    /// <summary>What the confirmation says: "Bookmark added" or "Already in your bookmarks".</summary>
    public string BookmarkConfirmationTextForReview => BookmarkStatus.Text;

    /// <summary>The name the confirmation's text box shows.</summary>
    public string BookmarkConfirmationNameForReview => BookmarkNameBox.Text;

    /// <summary>Types a name in the confirmation's box and presses Enter there: the handler's own path, no key.</summary>
    public void RenameInConfirmationForReview(string name)
    {
        BookmarkNameBox.Text = name;
        HideBookmarkConfirmation();
    }

    /// <summary>The confirmation's Remove button, by its own handler.</summary>
    public void RemoveInConfirmationForReview() => RemoveConfirmed();

    public string BookmarksPathForReview => _bookmarksPath;

    public int BookmarksCountForReview => _bookmarks.Count;

    /// <summary>The bookmarks shortcut, with the flyout kept inside the window as a click's is.</summary>
    public void ShowBookmarksForReview()
    {
        BookmarksFlyout.ShouldConstrainToRootBounds = true;
        RunShortcut(ShortcutCommand.ShowBookmarks);
    }

    public bool BookmarksFlyoutOpenForReview => BookmarksFlyout.IsOpen;

    /// <summary>The bookmarks list's lines as shown: "name | domain".</summary>
    public IReadOnlyList<string> BookmarkRowsForReview => [.. _bookmarkLines.Select(l => $"{l.Title} | {l.Domain}")];

    public bool BookmarksEmptyShownForReview => BookmarksEmpty.Visibility == Visibility.Visible;

    public string BookmarksEmptyTextForReview => BookmarksEmpty.Text;

    /// <summary>Rename on a line, then a new name and Enter: the handlers' own paths, no key.</summary>
    public void RenameBookmarkLineForReview(int index, string name)
    {
        BookmarkLine line = _bookmarkLines[index];
        BeginRenameLine(line);
        CommitRenameLine(line, name);
    }

    /// <summary>Remove in a line's menu, by its own handler.</summary>
    public void RemoveBookmarkLineForReview(int index) => RemoveBookmarkLine(_bookmarkLines[index]);

    /// <summary>Escape in the bookmarks list. Not a key: the handler's own close.</summary>
    public void PressEscapeInBookmarksForReview() => HideBookmarks();

    /// <summary>The pinned sites then the tabs, as the panel lists them.</summary>
    public IReadOnlyList<Guid> PanelOrderForReview => [.. _pinnedItems.Select(p => p.Item.Id), .. _tabItems.Select(p => p.Item.Id)];

    // ── The media card ───────────────────────────────────────────────────

    public bool MediaCardShownForReview => MediaCard.Visibility == Visibility.Visible;

    public double MediaCardHeightForReview => MediaCard.ActualHeight;

    public string MediaTitleForReview => _mediaShownTitle;

    public string MediaArtistForReview => _mediaShownArtist;

    /// <summary>Every text the media card shows now (each TextBlock under it), as a person reads the card.
    /// With the title button's tooltip, which holds the whole title and the site. Read only: what the card says about the tab that plays is judged by the walk, not changed here.</summary>
    public IReadOnlyList<string> MediaCardTextsForReview => [.. FindAll<TextBlock>(MediaCard).Select(t => t.Text),
         Microsoft.UI.Xaml.Controls.ToolTipService.GetToolTip(MediaTitleButton) as string ?? ""];

    /// <summary>What the panel shows to name an item: the title as its line reads it, and the site name
    /// the field shows for its address (empty when the page is not on the web). Empty list for an unknown item.</summary>
    public IReadOnlyList<string> PanelLabelsForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
            ? [panel.Tooltip, PanelSiteLabel(panel)]
            : [];

    /// <summary>Whether the media the card read last was paused (true when it read nothing).</summary>
    public bool MediaPausedForReview => _mediaLast?.Paused ?? true;

    public bool MediaReadForReview => _mediaLast is not null;

    public bool MediaMutedForReview => _mediaItem?.View?.CoreWebView2?.IsMuted ?? false;

    /// <summary>Runs a script in the page of an item, shown or not, and returns its JSON result (empty
    /// when the item has no page): what the walk reads of a tab it has left.</summary>
    public async Task<string> ExecuteScriptForReviewAsync(Guid id, string script)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View?.CoreWebView2 is not { } core) return "";
        return await core.ExecuteScriptAsync(script);
    }

    /// <summary>Whether the item's page counts as playing sound (the state the card and the automatic
    /// picture-in-picture read).</summary>
    public bool IsPlayingForReview(Guid id) => _byId.TryGetValue(id, out PanelItem? panel) && panel.IsPlaying;

    /// <summary>The item the card follows.</summary>
    public Guid? MediaItemForReview => _mediaItem?.Item.Id;

    /// <summary>The bar set to a fraction of the duration, as a key or the automation sets it; false while the bar is hidden.</summary>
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
