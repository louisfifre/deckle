using Deckle.Catalog;
using Deckle.Core;
using Deckle.Shell;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: the gestures as the self-check presses them ─────────────
//
// The method is the one Folders uses (FoldersWindow.Gestures): a gesture is
// pressed through the control's own UI Automation peer, the path a screen
// reader takes and the one a click ends in. A button is invoked, a text field
// takes its text (its peer offers no value pattern), a menu is opened as the
// pointer opens it and its entry invoked, a dialog's button is the template's
// own button. Nothing here sets what a gesture changes: the window's handlers do,
// and the walk then reads what the window shows.
//
// What no peer can do is said at each method. The window is shown with
// WS_EX_NOACTIVATE and never takes the keyboard (the run happens while the
// maintainer types), so a key is not pressed: Enter and Escape in the address
// field run the handler's own commit and cancel, after the text was typed
// (its text set, as typing sets it). A routed pointer event cannot be built
// outside the framework, so the middle click runs the handler's own close,
// and a drag of a tab moves the list's items as the ListView does while it
// reorders them, then runs the handler its DragItemsCompleted ends in.
//
// A flyout or a menu opened for the review is drawn inside the window
// (ShouldConstrainToRootBounds), so the off-screen window's capture sees it
// and no popup window reaches a monitor.
public sealed partial class BrowserWindow
{
    /// <summary>What a menu shows of one entry, as the walk reads it.</summary>
    public sealed record ReviewMenuEntry(string AutomationId, string Text, bool IsEnabled, bool Drawn);

    // ── The address field ────────────────────────────────────────────────

    /// <summary>The field takes the focus and the text, as typing leaves it. False when the field does not hold
    /// the text.</summary>
    public bool TypeAddressForReview(string text)
    {
        if (AddressRow.Visibility != Visibility.Visible) { TypeAddressNote = "the address row is hidden"; return false; }
        AddressBox.Focus(FocusState.Programmatic);
        // The value pattern first; this peer offers none (seen 2026-11-28), and
        // the text is then set as typing sets it.
        if (PeerOf(AddressBox)?.GetPattern(PatternInterface.Value) is IValueProvider value)
        {
            value.SetValue(text);
            TypeAddressNote = "value pattern";
        }
        else
        {
            AddressBox.Text = text;
            TypeAddressNote = "text property (the peer offers no value pattern)";
        }
        // Typing makes the list of suggestions; a text set from code is not
        // typing to the box, so the list is made as the typing handler makes it.
        UpdateSuggestions(text);
        return AddressBox.Text == text;
    }

    /// <summary>What the last typing found, for a failure's words.</summary>
    public string TypeAddressNote { get; private set; } = "";

    /// <summary>Enter in the field. Not a key: the handler's own commit.</summary>
    public void PressEnterInAddressForReview() => CommitAddress();

    // (The walk's choice of a suggestion is in BrowserWindow.ComfortReview.)

    /// <summary>Escape in the field. Not a key: the handler's own cancel.</summary>
    public void PressEscapeInAddressForReview() => CancelAddress();

    /// <summary>Ctrl+Z in the focused address field: its own undo, as the box does it. False when it had nothing to undo.</summary>
    public bool UndoInAddressForReview()
    {
        if (AddressInner is not { CanUndo: true } box) return false;
        box.Undo();
        return true;
    }

    /// <summary>Ctrl+Y (<paramref name="shiftZ"/> false) or Ctrl+Shift+Z in the address field, through the window's
    /// handler of text keys, not a key of the keyboard. Whether the handler took the key.</summary>
    public bool PressRedoInAddressForReview(bool shiftZ) =>
        HandleTextRedoKey(shiftZ ? new KeyGesture("Z", true, true) : new KeyGesture("Y", true), AddressInner);

    /// <summary>Whether the address field has something to redo.</summary>
    public bool AddressCanRedoForReview => AddressInner?.CanRedo == true;

    /// <summary>The text the address field shows.</summary>
    public string AddressTextForReview => AddressBox.Text;

    /// <summary>Whether the address field has the focus.</summary>
    public bool AddressHasFocusForReview => AddressFocused;

    // ── The button row ───────────────────────────────────────────────────

    public bool ClickBackForReview() => InvokeByAutomation(BackButton);
    public bool ClickForwardForReview() => InvokeByAutomation(ForwardButton);
    public bool ClickReloadForReview() => InvokeByAutomation(ReloadButton);
    /// <summary>The row's buttons in the order they are laid out, left to right
    /// then top to bottom, as the row draws them now.</summary>
    public string ButtonRowOrderForReview
    {
        get
        {
            (string Name, Button Button)[] buttons =
            [
                ("pane-toggle", PaneToggleButton), ("full-screen", FullScreenButton), ("capture", CaptureButton),
                ("back", BackButton), ("forward", ForwardButton), ("reload", ReloadButton),
            ];
            return string.Join(",", buttons
                .Select(b => (b.Name, At: b.Button.TransformToVisual(ButtonRow).TransformPoint(new Windows.Foundation.Point(0, 0))))
                .OrderBy(b => Math.Round(b.At.Y)).ThenBy(b => b.At.X)
                .Select(b => b.Name));
        }
    }

    public bool ClickFullScreenForReview() => InvokeByAutomation(FullScreenButton);
    public bool ClickCaptureForReview() => InvokeByAutomation(CaptureButton);

    public bool BackEnabledForReview => BackButton.IsEnabled;
    public bool ForwardEnabledForReview => ForwardButton.IsEnabled;

    /// <summary>The panel's own button (the first of the row, or of the rail's column).</summary>
    public bool ClickPaneToggleForReview() => InvokeByAutomation(PaneToggleButton);

    /// <summary>The button a narrow window draws over the page.</summary>
    public bool ClickNarrowToggleForReview() =>
        NarrowToggleButton.Visibility == Visibility.Visible && InvokeByAutomation(NarrowToggleButton);

    public bool PaneOpenForReview => _pane.IsOpen;

    /// <summary>True while the panel hides behind the page: a narrow window.</summary>
    public bool PaneOverPageForReview => _pane.IsOverPage;

    public bool NarrowToggleShownForReview => NarrowToggleButton.Visibility == Visibility.Visible;

    /// <summary>Sizes the window as a person drags its edge, in device-independent pixels.</summary>
    public void ResizeForReview(int widthDips, int heightDips)
    {
        double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(widthDips * scale), (int)(heightDips * scale)));
    }

    // ── The tabs and the pinned tiles ────────────────────────────────────

    public bool ClickNewTabForReview() => InvokeByAutomation(NewTabButton);

    /// <summary>The tab's own close button, shown as the pointer over the
    /// line shows it, invoked as a click presses it.</summary>
    public bool ClickCloseButtonOfTabForReview(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || TabList.ContainerFromItem(panel) is not DependencyObject container) return false;
        panel.IsHovered = true;
        Button? close = FindAll<Button>(container).FirstOrDefault(b => ReferenceEquals(b.Tag, panel));
        bool pressed = close is not null && close.Visibility == Visibility.Visible && InvokeByAutomation(close);
        panel.IsHovered = false;
        return pressed;
    }

    /// <summary>The pointer over a tab's line (true) or gone (false), as its
    /// PointerEntered and PointerExited set it.</summary>
    public void HoverTabForReview(Guid id, bool hovered)
    {
        if (_byId.TryGetValue(id, out PanelItem? panel)) panel.IsHovered = hovered;
    }

    /// <summary>The shown page enters (true) or leaves (false) its full
    /// screen, as the engine's ContainsFullScreenElementChanged reports it:
    /// the handler, because the engine refuses the Fullscreen API to a window
    /// that never takes the focus.</summary>
    public void PageFullScreenForReview(bool contains)
    {
        if (_shown is { } panel) OnPageFullScreenChanged(panel, contains);
    }

    /// <summary>Whether the tab's line draws more than its icon: its title or
    /// its close button, laid out with a width.</summary>
    public bool TabLineBeyondIconForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && TabList.ContainerFromItem(panel) is DependencyObject container
        // A FontIcon draws its glyph with a TextBlock of its own: the title is the one that reads the title.
        && (FindAll<TextBlock>(container).Any(t => t.Text == panel.Tooltip && t.Visibility == Visibility.Visible && t.ActualWidth > 0)
            || FindAll<Button>(container).Any(b => b.Visibility == Visibility.Visible && b.ActualWidth > 0));

    /// <summary>Whether the tab's line draws its close cross.</summary>
    public bool TabCloseShownForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && TabList.ContainerFromItem(panel) is DependencyObject container
        && FindAll<Button>(container).Any(b => b.Visibility == Visibility.Visible && b.ActualWidth > 0);

    /// <summary>A middle click on the tab's line. Not a pointer event: the
    /// handler's own close.</summary>
    public bool MiddleClickTabForReview(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return false;
        CloseByMiddleClick(panel);
        return true;
    }

    /// <summary>Drags a tab to another place in the list. Not a pointer drag:
    /// the list's items are moved as the ListView moves them while it reorders,
    /// then the handler the end of its drag runs.</summary>
    public bool DragTabForReview(Guid id, int toIndex)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return false;
        int from = _tabItems.IndexOf(panel);
        if (from < 0 || toIndex < 0 || toIndex >= _tabItems.Count) return false;
        _syncing++;
        _tabItems.Move(from, toIndex);
        _syncing--;
        FollowTabOrder([panel]);
        return true;
    }

    /// <summary>The tab's own context menu (a right click on its line), its entries once drawn.</summary>
    public Task<IReadOnlyList<ReviewMenuEntry>> OpenTabMenuForReviewAsync(Guid id) =>
        OpenContextMenuAsync(id, panel => FindAll<Grid>(TabList).FirstOrDefault(g => ReferenceEquals(g.DataContext, panel) && g.ContextFlyout is not null));

    /// <summary>The pinned tile's context menu, its entries once drawn.</summary>
    public Task<IReadOnlyList<ReviewMenuEntry>> OpenTileMenuForReviewAsync(Guid id) =>
        OpenContextMenuAsync(id, panel => TileOf(panel)?.Child as Grid);

    // The item container the grid has realized for a pinned item, if it has.
    private ItemContainer? TileOf(PanelItem panel)
    {
        int index = _pinnedItems.IndexOf(panel);
        return index >= 0 ? FindAll<ItemsRepeater>(PinnedGrid).FirstOrDefault()?.TryGetElement(index) as ItemContainer : null;
    }

    private async Task<IReadOnlyList<ReviewMenuEntry>> OpenContextMenuAsync(Guid id, Func<PanelItem, Grid?> lineOf)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return [];
        Grid? line = lineOf(panel);
        if (line?.ContextFlyout is not FlyoutBase flyout) return [];
        CloseMenusForReview();
        flyout.ShouldConstrainToRootBounds = true;
        flyout.ShowAt(line);
        MenuFlyoutPresenter? presenter = null;
        await WaitForAsync(() => (presenter = OpenMenuPresenters().FirstOrDefault()) is { IsLoaded: true });
        return presenter is null ? [] : Entries(presenter);
    }

    /// <summary>An entry of the open menu, chosen as a click chooses it.</summary>
    public bool ChooseMenuEntryForReview(string automationId) =>
        OpenMenuPresenters()
            .SelectMany(p => p.Items.OfType<MenuFlyoutItemBase>())
            .FirstOrDefault(e => AutomationProperties.GetAutomationId(e) == automationId) is { } entry
        && InvokeByAutomation(entry);

    public void CloseMenusForReview()
    {
        foreach (Microsoft.UI.Xaml.Controls.Primitives.Popup popup in OpenPopups())
            if (popup.Child is not null && FindAll<MenuFlyoutPresenter>(popup.Child).Any()) popup.IsOpen = false;
    }

    /// <summary>A pinned tile clicked: the item container's own invoke, which
    /// raises the grid's ItemInvoked as a click does.</summary>
    public bool ClickPinnedTileForReview(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return false;
        ItemContainer? tile = TileOf(panel);
        return tile is not null && InvokeByAutomation(tile);
    }

    /// <summary>Adds a pinned site that has not started, as one restored from
    /// the session is at startup: an entry with no web view until its tile is
    /// first clicked. The selection stays where it was. Returns its id.</summary>
    public Guid AddPinnedEntryForReview(Uri uri)
    {
        Guid? before = _session.SelectedId;
        BrowserItem item = _session.OpenTab(uri.AbsoluteUri);
        _session.Pin(item.Id);
        if (before is { } keep) _session.Select(keep);
        PanelItem panel = Register(item);
        _pinnedItems.Add(panel);
        SyncSelectionUi();
        return item.Id;
    }

    /// <summary>Waits for the item's web view to answer a script: what a wake
    /// or a first load costs once its tile was clicked.</summary>
    public async Task WaitAnswersForReviewAsync(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return;
        await panel.Loaded.Task;
        await panel.View!.CoreWebView2.ExecuteScriptAsync("1");
    }

    /// <summary>Whether the item has a web view started and not suspended.</summary>
    public bool IsAwakeForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel) && panel.View?.CoreWebView2 is { IsSuspended: false };

    /// <summary>The D1.3 probe's condition, read from the visual tree and
    /// changing nothing: the item's web view element is the one shown (Visible,
    /// loaded in the tree, laid out) and the other item's web view is no longer
    /// Visible.</summary>
    public bool ShownInTreeForReview(Guid id, Guid otherId)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View is not { } view) return false;
        bool shown = view.Visibility == Visibility.Visible && view.IsLoaded && view.ActualWidth > 0 && view.ActualHeight > 0;
        bool otherVisible = _byId.TryGetValue(otherId, out PanelItem? other) && other.View is { Visibility: Visibility.Visible };
        return shown && !otherVisible;
    }

    /// <summary>A walk's set-up, not a probe: mutes or unmutes the item's web view
    /// so that a walk's sound never reaches the maintainer's speakers. WebView2
    /// keeps IsDocumentPlayingAudio true while the view is muted, so the page
    /// still counts as playing. True when the item has a web view.</summary>
    public bool SetMutedForReview(Guid id, bool muted)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View?.CoreWebView2 is not { } core) return false;
        core.IsMuted = muted;
        return true;
    }

    /// <summary>What a web view's settings hold and where its environment keeps its data.</summary>
    public sealed record ReviewWebViewSettings(
        bool WebMessageEnabled, bool HostObjectsAllowed, bool DevToolsEnabled,
        bool AutofillEnabled, bool PasswordSaveEnabled, string UserDataFolder);

    /// <summary>Reads the settings of the item's web view (not the DevTools protocol: AreDevToolsEnabled
    /// is the F12 window's switch, which a walk's protocol calls do not need). Null when it has no web view.
    /// Read only.</summary>
    public ReviewWebViewSettings? WebViewSettingsForReview(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View?.CoreWebView2 is not { } core) return null;
        CoreWebView2Settings s = core.Settings;
        return new ReviewWebViewSettings(
            s.IsWebMessageEnabled, s.AreHostObjectsAllowed, s.AreDevToolsEnabled,
            s.IsGeneralAutofillEnabled, s.IsPasswordAutosaveEnabled, core.Environment.UserDataFolder);
    }

    /// <summary>Whether the item's tile or line is drawn as the selected one.</summary>
    public bool ShowsSelectedForReview(Guid id) => _byId.TryGetValue(id, out PanelItem? panel) && panel.IsSelected;

    public bool HasWebViewForReview(Guid id) => _byId.TryGetValue(id, out PanelItem? panel) && panel.View?.CoreWebView2 is not null;

    /// <summary>The tab lines' items, top to bottom.</summary>
    public IReadOnlyList<Guid> TabOrderForReview => [.. _tabItems.Select(p => p.Item.Id)];

    public IReadOnlyList<Guid> PinnedOrderForReview => [.. _pinnedItems.Select(p => p.Item.Id)];

    /// <summary>What the shown item's title says, for the walk's comparison with the page's.</summary>
    public string ShownTitleForReview => _shown?.Title ?? "";

    // ── The foot and the address row's buttons ───────────────────────────

    /// <summary>The downloads button, invoked as a click: it opens its flyout.</summary>
    public bool ClickDownloadsForReview()
    {
        DownloadsFlyout.ShouldConstrainToRootBounds = true;
        return InvokeByAutomation(DownloadsButton);
    }

    public bool DownloadsFlyoutOpenForReview => DownloadsFlyout.IsOpen;

    /// <summary>The site-settings icon, invoked as a click: it opens its flyout.</summary>
    public bool ClickSiteSettingsForReview()
    {
        SiteSettingsFlyout.ShouldConstrainToRootBounds = true;
        return SiteSettingsButton.IsEnabled && InvokeByAutomation(SiteSettingsButton);
    }

    public bool SiteSettingsFlyoutOpenForReview => SiteSettingsFlyout.IsOpen;

    public void HideSiteSettingsForReview() => SiteSettingsFlyout.Hide();

    // ── The notices above the page ───────────────────────────────────────

    /// <summary>Shows the "no secure connection" notice for the shown page as a
    /// failed https upgrade of <paramref name="http"/> would. The button is
    /// then pressed through its own peer.</summary>
    public void ShowNoSecureNoticeForReview(Uri http)
    {
        if (_shown is not { } panel) return;
        panel.UpgradedFrom = http;
        panel.Notice = PageNotice.NoSecureConnection;
        UpdateNotice();
    }

    /// <summary>Shows the "page stopped working" notice for the shown page as a
    /// failed render process would.</summary>
    public void ShowCrashedNoticeForReview()
    {
        if (_shown is not { } panel) return;
        panel.Notice = PageNotice.Crashed;
        UpdateNotice();
    }

    /// <summary>Asks the engine to end the shown page's render process
    /// (chrome://kill); the crash notice then comes from the engine's own event.</summary>
    public void KillRenderProcessForReview() => ShownCore?.Navigate("chrome://kill");

    public PageNotice NoticeForReview => _shown?.Notice ?? PageNotice.None;

    public bool NoticeOpenForReview => NoticeBar.IsOpen;

    public string NoticeButtonTextForReview => PageNoticeButton.Content as string ?? "";

    /// <summary>The notice's button, invoked as a click.</summary>
    public bool ClickNoticeButtonForReview() => NoticeBar.IsOpen && InvokeByAutomation(PageNoticeButton);

    /// <summary>Whether the engine allows http for a host from now on ("Continue anyway" kept).</summary>
    public bool HttpAllowedForReview(string host) => _https.Upgrade(new Uri($"http://{host}/")) is null;

    // ── The permission dialog ────────────────────────────────────────────

    /// <summary>The permission dialog's own Allow or Block button, found in the
    /// dialog's template and invoked as a click.</summary>
    public bool ClickPermissionButtonForReview(bool allow)
    {
        if (_permissionDialog is not { IsLoaded: true } dialog) return false;
        Button? button = FindAll<Button>(dialog).FirstOrDefault(b => b.Name == (allow ? "PrimaryButton" : "SecondaryButton"));
        return button is not null && InvokeByAutomation(button);
    }

    // ── What the walk reads ──────────────────────────────────────────────

    /// <summary>How many top-level navigations of any page of this window completed.</summary>
    public int CompletedNavigationsForReview => _completedNavigations;

    /// <summary>Whether the pinned tile of the item is laid out in the grid.</summary>
    public bool PinnedTileDrawnForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && TileOf(panel) is { ActualWidth: > 0, ActualHeight: > 0 };

    /// <summary>The UI thread's stalls since the process began: ticks of the
    /// 100 ms watch that came more than 200 ms late, and the worst lateness.</summary>
    public (long Count, long WorstMs) UiStallsForReview => BrowserActivity.Stalls;

    /// <summary>Whether the 100 ms stall watch runs now (it stops at rest).</summary>
    public bool StallWatchRunningForReview => BrowserActivity.Watching;

    /// <summary>Forgets the answer kept for a site's permission, as the
    /// site settings' Remove does.</summary>
    public void ForgetPermissionForReview(string origin, PermissionKind kind)
    {
        _permissions.Remove(origin, kind);
        SavePermissions();
    }

    // ── UI Automation and the tree ───────────────────────────────────────

    private static AutomationPeer? PeerOf(UIElement element) =>
        FrameworkElementAutomationPeer.FromElement(element) ?? FrameworkElementAutomationPeer.CreatePeerForElement(element);

    // The control's own invoke: a click for a button, a menu entry or a
    // container. False when the control is disabled or offers none.
    private static bool InvokeByAutomation(UIElement element) =>
        element is not Control { IsEnabled: false } && InvokePeer(PeerOf(element));

    // The same, for a peer the caller found: a list's item peer is made by the list's own peer,
    // and one made for the item alone offers no pattern.
    private static bool InvokePeer(AutomationPeer? peer)
    {
        if (peer?.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke) invoke.Invoke();
        else if (peer?.GetPattern(PatternInterface.Toggle) is IToggleProvider toggle) toggle.Toggle();
        else if (peer?.GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider selection) selection.Select();
        else return false;
        return true;
    }

    private static IEnumerable<T> FindAll<T>(DependencyObject? parent) where T : DependencyObject
    {
        if (parent is null) yield break;
        if (parent is T self) yield return self;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            foreach (T found in FindAll<T>(VisualTreeHelper.GetChild(parent, i))) yield return found;
    }

    private IReadOnlyList<Microsoft.UI.Xaml.Controls.Primitives.Popup> OpenPopups() =>
        Content?.XamlRoot is { } root ? VisualTreeHelper.GetOpenPopupsForXamlRoot(root) : [];

    private List<MenuFlyoutPresenter> OpenMenuPresenters()
    {
        List<MenuFlyoutPresenter> found = [];
        foreach (Microsoft.UI.Xaml.Controls.Primitives.Popup popup in OpenPopups())
            found.AddRange(FindAll<MenuFlyoutPresenter>(popup.Child));
        return found;
    }

    private static IReadOnlyList<ReviewMenuEntry> Entries(MenuFlyoutPresenter presenter) =>
    [
        .. presenter.Items.OfType<MenuFlyoutItem>().Select(e => new ReviewMenuEntry(
            AutomationProperties.GetAutomationId(e), e.Text, e.IsEnabled, e.ActualHeight > 0 && e.Visibility == Visibility.Visible)),
    ];

    // A popup opens and lays out over the next frames.
    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int waited = 0; !condition() && waited < 2000; waited += 50) await Task.Delay(50);
        await Task.Delay(100);
    }
}
