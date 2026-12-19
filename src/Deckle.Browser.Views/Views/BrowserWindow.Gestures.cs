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

public sealed partial class BrowserWindow
{
    public sealed record ReviewMenuEntry(string AutomationId, string Text, bool IsEnabled, bool Drawn, bool? IsOn = null);

    public bool TypeAddressForReview(string text)
    {
        if (AddressRow.Visibility != Visibility.Visible) { TypeAddressNote = "the address row is hidden"; return false; }
        AddressBox.Focus(FocusState.Programmatic);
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
        UpdateSuggestions(text);
        return AddressBox.Text == text;
    }

    public string TypeAddressNote { get; private set; } = "";

    public void PressEnterInAddressForReview() => CommitAddress();

    public void PressEscapeInAddressForReview() => CancelAddress();

    public string AddressTextForReview => AddressBox.Text;

    public bool AddressHasFocusForReview => AddressFocused;

    public bool ClickBackForReview() => InvokeByAutomation(BackButton);
    public bool ClickForwardForReview() => InvokeByAutomation(ForwardButton);
    public bool ClickReloadForReview() => InvokeByAutomation(ReloadButton);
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

    public bool ClickPaneToggleForReview() => InvokeByAutomation(PaneToggleButton);

    public bool ClickNarrowToggleForReview() =>
        NarrowToggleButton.Visibility == Visibility.Visible && InvokeByAutomation(NarrowToggleButton);

    public bool PaneOpenForReview => _pane.IsOpen;

    public bool PaneOverPageForReview => _pane.IsOverPage;

    public bool NarrowToggleShownForReview => NarrowToggleButton.Visibility == Visibility.Visible;

    public void ResizeForReview(int widthDips, int heightDips)
    {
        double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(widthDips * scale), (int)(heightDips * scale)));
    }

    public bool ClickNewTabForReview() => InvokeByAutomation(NewTabButton);

    public bool ClickCloseButtonOfTabForReview(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || TabList.ContainerFromItem(panel) is not DependencyObject container) return false;
        panel.IsHovered = true;
        Button? close = FindAll<Button>(container).FirstOrDefault(b => ReferenceEquals(b.Tag, panel));
        bool pressed = close is not null && close.Visibility == Visibility.Visible && InvokeByAutomation(close);
        panel.IsHovered = false;
        return pressed;
    }

    public void HoverTabForReview(Guid id, bool hovered)
    {
        if (_byId.TryGetValue(id, out PanelItem? panel)) panel.IsHovered = hovered;
    }

    public void PageFullScreenForReview(bool contains)
    {
        if (_shown is { } panel) OnPageFullScreenChanged(panel, contains);
    }

    public bool TabLineBeyondIconForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && TabList.ContainerFromItem(panel) is DependencyObject container
        && (FindAll<TextBlock>(container).Any(t => t.Text == panel.Tooltip && t.Visibility == Visibility.Visible && t.ActualWidth > 0)
            || FindAll<Button>(container).Any(b => b.Visibility == Visibility.Visible && b.ActualWidth > 0));

    public bool TabCloseShownForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && TabList.ContainerFromItem(panel) is DependencyObject container
        && FindAll<Button>(container).Any(b => b.Visibility == Visibility.Visible && b.ActualWidth > 0);

    public bool MiddleClickTabForReview(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return false;
        CloseByMiddleClick(panel);
        return true;
    }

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

    public Task<IReadOnlyList<ReviewMenuEntry>> OpenTabMenuForReviewAsync(Guid id) =>
        OpenContextMenuAsync(id, panel => FindAll<Grid>(TabList).FirstOrDefault(g => ReferenceEquals(g.DataContext, panel) && g.ContextFlyout is not null));

    public Task<IReadOnlyList<ReviewMenuEntry>> OpenTileMenuForReviewAsync(Guid id) =>
        OpenContextMenuAsync(id, panel => TileOf(panel)?.Child as Grid);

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

    public bool ClickPinnedTileForReview(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return false;
        ItemContainer? tile = TileOf(panel);
        return tile is not null && InvokeByAutomation(tile);
    }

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

    public async Task WaitAnswersForReviewAsync(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return;
        await panel.Loaded.Task;
        await panel.View!.CoreWebView2.ExecuteScriptAsync("1");
    }

    public bool IsAwakeForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel) && panel.View?.CoreWebView2 is { IsSuspended: false };

    public bool ShownInTreeForReview(Guid id, Guid otherId)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View is not { } view) return false;
        bool shown = view.Visibility == Visibility.Visible && view.IsLoaded && view.ActualWidth > 0 && view.ActualHeight > 0;
        bool otherVisible = _byId.TryGetValue(otherId, out PanelItem? other) && other.View is { Visibility: Visibility.Visible };
        return shown && !otherVisible;
    }

    // WebView2 keeps IsDocumentPlayingAudio true while the view is muted
    public bool SetMutedForReview(Guid id, bool muted)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View?.CoreWebView2 is not { } core) return false;
        core.IsMuted = muted;
        return true;
    }

    public sealed record ReviewWebViewSettings(
        bool WebMessageEnabled, bool HostObjectsAllowed, bool DevToolsEnabled,
        bool AutofillEnabled, bool PasswordSaveEnabled, string UserDataFolder);

    public ReviewWebViewSettings? WebViewSettingsForReview(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View?.CoreWebView2 is not { } core) return null;
        CoreWebView2Settings s = core.Settings;
        return new ReviewWebViewSettings(
            s.IsWebMessageEnabled, s.AreHostObjectsAllowed, s.AreDevToolsEnabled,
            s.IsGeneralAutofillEnabled, s.IsPasswordAutosaveEnabled, core.Environment.UserDataFolder);
    }

    public bool ShowsSelectedForReview(Guid id) => _byId.TryGetValue(id, out PanelItem? panel) && panel.IsSelected;

    public bool HasWebViewForReview(Guid id) => _byId.TryGetValue(id, out PanelItem? panel) && panel.View?.CoreWebView2 is not null;

    public IReadOnlyList<Guid> TabOrderForReview => [.. _tabItems.Select(p => p.Item.Id)];

    public IReadOnlyList<Guid> PinnedOrderForReview => [.. _pinnedItems.Select(p => p.Item.Id)];

    public string ShownTitleForReview => _shown?.Title ?? "";

    public bool ClickDownloadsForReview()
    {
        DownloadsFlyout.ShouldConstrainToRootBounds = true;
        return InvokeByAutomation(DownloadsButton);
    }

    public bool DownloadsFlyoutOpenForReview => DownloadsFlyout.IsOpen;

    public bool ClickSiteSettingsForReview()
    {
        SiteSettingsFlyout.ShouldConstrainToRootBounds = true;
        return SiteSettingsButton.IsEnabled && InvokeByAutomation(SiteSettingsButton);
    }

    public bool SiteSettingsFlyoutOpenForReview => SiteSettingsFlyout.IsOpen;

    public void HideSiteSettingsForReview() => SiteSettingsFlyout.Hide();

    public void ShowNoSecureNoticeForReview(Uri http)
    {
        if (_shown is not { } panel) return;
        panel.UpgradedFrom = http;
        panel.Notice = PageNotice.NoSecureConnection;
        UpdateNotice();
    }

    public void ShowCrashedNoticeForReview()
    {
        if (_shown is not { } panel) return;
        panel.Notice = PageNotice.Crashed;
        UpdateNotice();
    }

    public void KillRenderProcessForReview() => ShownCore?.Navigate("chrome://kill");

    public PageNotice NoticeForReview => _shown?.Notice ?? PageNotice.None;

    public bool NoticeOpenForReview => NoticeBar.IsOpen;

    public string NoticeButtonTextForReview => PageNoticeButton.Content as string ?? "";

    public bool ClickNoticeButtonForReview() => NoticeBar.IsOpen && InvokeByAutomation(PageNoticeButton);

    public bool HttpAllowedForReview(string host) => _https.Upgrade(new Uri($"http://{host}/")) is null;

    public bool ClickPermissionButtonForReview(bool allow)
    {
        if (_permissionDialog is not { IsLoaded: true } dialog) return false;
        Button? button = FindAll<Button>(dialog).FirstOrDefault(b => b.Name == (allow ? "PrimaryButton" : "SecondaryButton"));
        return button is not null && InvokeByAutomation(button);
    }

    public int CompletedNavigationsForReview => _completedNavigations;

    public bool PinnedTileDrawnForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && TileOf(panel) is { ActualWidth: > 0, ActualHeight: > 0 };

    public (long Count, long WorstMs) UiStallsForReview => BrowserActivity.Stalls;

    public bool StallWatchRunningForReview => BrowserActivity.Watching;

    public void ForgetPermissionForReview(string origin, PermissionKind kind)
    {
        _permissions.Remove(origin, kind);
        SavePermissions();
    }

    private static AutomationPeer? PeerOf(UIElement element) =>
        FrameworkElementAutomationPeer.FromElement(element) ?? FrameworkElementAutomationPeer.CreatePeerForElement(element);

    private static bool InvokeByAutomation(UIElement element) =>
        element is not Control { IsEnabled: false } && InvokePeer(PeerOf(element));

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
            AutomationProperties.GetAutomationId(e), e.Text, e.IsEnabled, e.ActualHeight > 0 && e.Visibility == Visibility.Visible,
            (e as SwitchMenuItem)?.IsOn)),
    ];

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int waited = 0; !condition() && waited < 2000; waited += 50) await Task.Delay(50);
        await Task.Delay(100);
    }
}
