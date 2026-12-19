using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Shell.WindowChrome;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Windows.Storage.Streams;
using Windows.System;
using WinRT.Interop;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow : Window
{
    private const string WindowKey = "browser";
    private const string ModuleKey = "browser";

    private readonly bool _isPrivate;
    private readonly IntPtr _hwnd;
    private readonly NavigationPane _pane;
    private readonly BrowserSession _session;
    private readonly string _sessionPath = Path.Combine(AppPaths.GetModuleDirectory(ModuleKey), "session.json");
    private readonly ObservableCollection<PanelItem> _pinnedItems = [];
    private readonly ObservableCollection<PanelItem> _tabItems = [];
    private readonly Dictionary<Guid, PanelItem> _byId = [];
    private readonly Dictionary<Guid, Action> _detachClip = [];
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _saveTimer;
    private readonly string _historyPath = Path.Combine(AppPaths.GetModuleDirectory(ModuleKey), "history.json");
    private readonly History _history;
    private readonly SearchEngines _engines;
    private readonly BrowserSettings _settings;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _historyTimer;
    private readonly ClosedTabs _closedTabs = new();
    private CoreWebView2Environment? _environment;
    private PanelItem? _shown;
    private PanelItem? _beside;
    private PanelItem? _splitLeft;
    private Uri? _current;
    private int _syncing;
    private int _completedNavigations;

    private static Task<CoreWebView2Environment>? _environmentTask;

    private static int _environmentGeneration = 1;

    public BrowserWindow() : this(false)
    {
    }

    public BrowserWindow(bool isPrivate) : this(isPrivate, null)
    {
    }

    public BrowserWindow(Uri appAddress) : this(false, appAddress)
    {
    }

    private BrowserWindow(bool isPrivate, Uri? appAddress)
    {
        _isPrivate = isPrivate;
        _app = appAddress;
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);

        if (_app is null)
        {
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(ButtonRow);
            AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        }
        else
        {
            ConfigureAppTitleBar();
        }

        SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop();
        Title = _app is null ? BrowserText.Get("Window_Title") : SiteName.Display(_app);

        double dpiScale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Min((int)(1280 * dpiScale), workArea.Width),
            Math.Min((int)(860 * dpiScale), workArea.Height)));

        var presenter = OverlappedPresenter.Create();
        presenter.IsMinimizable = true;
        presenter.IsMaximizable = true;
        presenter.IsResizable = true;
        presenter.PreferredMinimumWidth = (int)(400 * dpiScale);
        presenter.PreferredMinimumHeight = (int)(400 * dpiScale);
        AppWindow.SetPresenter(presenter);
        _overlapped = presenter;
        SwitchPresenter = SwitchPresenterOnScreen;
        PickCaptureFile = PickCaptureFileOnScreenAsync;
        if (_app is null) WireCaptionButtons();

        string? icoPath = _app is not null && File.Exists(AppIconPath) ? AppIconPath : IconAssets.ResolvePath(false);
        if (icoPath is not null) AppWindow.SetIcon(icoPath);

        if (_app is null || BrowserAdblock.Converter is null) BrowserAdblock.Converter = ConvertUboResourcesAsync;
        BrowserAdblock.Start();
        BrowserActivity.Start(DispatcherQueue);

        _pane = NavigationPane.Attach(Nav, WindowKey);
        _pane.Changed += ApplyPaneState;
        Nav.SizeChanged += (_, _) => FitPanelHeight();
        PanelRoot.Loaded += (_, _) => FitPanelHeight();
        ApplyPaneState();

        bool sessionSetAside = false;
        _session = KeepsSession ? SessionStore.Load(_sessionPath, out sessionSetAside) : new BrowserSession();
        Nav.OpenPaneLength = _session.PanelWidth;
        if (sessionSetAside) ShowSessionBar();
        if (_app is not null) _session.OpenTab(_app.AbsoluteUri);
        if (_isPrivate)
        {
            PrivateLabel.Visibility = Visibility.Visible;
            PinnedGrid.Visibility = Visibility.Collapsed;
        }
        _permissions = _isPrivate ? new SitePermissions() : SitePermissions.Load(PermissionsPath);
        if (_session.Pinned.Count == 0 && _session.Tabs.Count == 0) _session.OpenTab("about:blank");
        foreach (BrowserItem item in _session.Pinned) _pinnedItems.Add(Register(item));
        foreach (BrowserItem item in _session.Tabs) _tabItems.Add(Register(item));
        PinnedGrid.ItemsSource = _pinnedItems;
        TabList.ItemsSource = _tabItems;

        _saveTimer = DispatcherQueue.CreateTimer();
        _saveTimer.Interval = TimeSpan.FromMilliseconds(500);
        _saveTimer.IsRepeating = false;
        _saveTimer.Tick += (_, _) => SaveSession();
        _session.Changed += (_, _) =>
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        };

        _history = KeepsSession ? HistoryStore.Load(_historyPath) : new History();
        _engines = _app is null ? SearchEnginesStore.Load(EnginesPath) : new SearchEngines();
        _settings = _app is null ? BrowserSettingsStore.Load(SettingsPath) : new BrowserSettings();
        _settings.Changed += (_, _) => ApplySettings();
        ApplySettings();
        _historyTimer = DispatcherQueue.CreateTimer();
        _historyTimer.Interval = TimeSpan.FromSeconds(2);
        _historyTimer.IsRepeating = false;
        _historyTimer.Tick += (_, _) => SaveHistory();
        _history.Changed += (_, _) =>
        {
            _historyTimer.Stop();
            _historyTimer.Start();
        };
        InitBookmarks();
        WireKeys();
        WireMedia();
        if (_app is not null) ConfigureAsApp();

        Closed += (_, _) =>
        {
            _historyTimer.Stop();
            SaveHistory();
            StopMediaTimer();
            if (BrowserAdblock.Converter is { } mine && ReferenceEquals(mine.Target, this)) BrowserAdblock.Converter = null;
            _saveTimer.Stop();
            SaveSession();
            DetachEnvironment();
            BrowserActivity.Flush();
            if (_app is not null) ForgetAppIdentity();
        };

        ApplySelection();
    }

    private void OnPaneToggleClick(object sender, RoutedEventArgs e) => TogglePanel();

    private void OnFullScreenClick(object sender, RoutedEventArgs e) => ToggleFullScreen();
    private void OnCaptureClick(object sender, RoutedEventArgs e) => _ = CapturePageAsync();

    private void ApplyPaneState()
    {
        bool open = _pane.IsOpen;
        AddressRow.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        PrivateLabel.Visibility = _isPrivate && open ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(SettingsButton, open ? 2 : 0);
        Grid.SetRow(SettingsButton, open ? 0 : 1);
        ButtonStackLeft.Orientation = ButtonStackRight.Orientation = open ? Orientation.Horizontal : Orientation.Vertical;
        Grid.SetColumn(ButtonStackRight, open ? 2 : 0);
        Grid.SetRow(ButtonStackRight, open ? 0 : 1);
        ButtonStackRight.Margin = open ? new Thickness(0, 4, 4, 4) : new Thickness(4, 0, 0, 4);
        ButtonStackRight.HorizontalAlignment = open ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        ApplyPanelGrip();
        NarrowToggleButton.Visibility = _pane.IsOverPage && !open && !_fullScreen && _app is null ? Visibility.Visible : Visibility.Collapsed;
        PinnedLayout.MinItemWidth = open ? 64 : 36;
        if (_isPrivate) PinnedGrid.Visibility = Visibility.Collapsed;
        PinnedGrid.Margin = open ? new Thickness(8, 0, 8, 8) : new Thickness(4, 0, 4, 8);
        NewTabButton.Margin = open ? new Thickness(8, 0, 8, 4) : new Thickness(4, 0, 4, 4);
        foreach (PanelItem panel in _byId.Values) panel.InRail = !open;
        UpdateMediaCard();
    }

    private void FitPanelHeight()
    {
        if (Nav.ActualHeight <= 0) return;
        double top = PanelRoot.TransformToVisual(Nav).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
        PanelRoot.Height = Math.Max(0, Nav.ActualHeight - top);
    }

    private PanelItem Register(BrowserItem item)
    {
        var panel = new PanelItem(item) { Title = item.Title, InRail = _pane is { IsOpen: false } };
        _byId[item.Id] = panel;
        LoadCachedIcon(panel);
        return panel;
    }

    private IEnumerable<PanelItem> AllItems => _byId.Values;

    private int IndexOfTab(BrowserItem item)
    {
        for (int i = 0; i < _session.Tabs.Count; i++)
            if (_session.Tabs[i].Id == item.Id) return i;
        return -1;
    }

    private PanelItem AddTab(string url, int? at = null, bool adopt = false)
    {
        BrowserItem item = _session.OpenTab(url, at);
        PanelItem panel = Register(item);
        panel.Started = adopt;
        _syncing++;
        _tabItems.Insert(IndexOfTab(item), panel);
        _syncing--;
        ApplySelection();
        return panel;
    }

    private void SelectItem(PanelItem panel)
    {
        LeaveSettings();
        _session.Select(panel.Item.Id);
        ApplySelection();
    }

    private void PinItem(PanelItem panel)
    {
        if (panel.Item.IsPinned) return;
        _session.Pin(panel.Item.Id);
        _syncing++;
        _tabItems.Remove(panel);
        _pinnedItems.Add(panel);
        _syncing--;
        SyncSelectionUi();
    }

    private void UnpinItem(PanelItem panel)
    {
        if (!panel.Item.IsPinned) return;
        _session.Unpin(panel.Item.Id);
        _syncing++;
        _pinnedItems.Remove(panel);
        _tabItems.Insert(0, panel);
        _syncing--;
        SyncSelectionUi();
    }

    private void CloseItem(PanelItem panel)
    {
        if (panel.Item.IsPinned) return;
        _closedTabs.Push(panel.Item.Url, panel.Item.Title);
        PanelItem? partner = DissolveSplitOf(panel);
        _session.Close(panel.Item.Id);
        ForgetMedia(panel);
        _syncing++;
        _tabItems.Remove(panel);
        _syncing--;
        _byId.Remove(panel.Item.Id);
        if (_shown == panel) _shown = null;
        DisposeView(panel);
        if (partner is not null) _session.Select(partner.Item.Id);

        if (_session.Pinned.Count == 0 && _session.Tabs.Count == 0) AddTab("about:blank");
        else ApplySelection();
    }

    private void DisposeView(PanelItem panel)
    {
        if (panel.View is not { } view) return;
        panel.View = null;
        if (_detachClip.Remove(panel.Item.Id, out Action? detach)) detach();
        PageHost.Children.Remove(view);
        try { view.Close(); }
        catch (Exception) { }
    }

    private void ApplySelection()
    {
        PanelItem? next = _session.SelectedId is { } id && _byId.TryGetValue(id, out PanelItem? found) ? found : null;
        PanelItem? previous = _shown;
        if (_beside is not null && next is not null && previous is not null && next == _beside) _beside = previous;
        else if (_beside is not null && next != previous) EndSplit();
        _shown = next;
        if (previous != next) CloseFind();
        if (previous != next) LeavePageFullScreen();
        if (previous != next && previous is not null && previous != _beside) LeaveForPictureInPicture(previous);
        if (previous != next && next is not null) ReturnFromPictureInPicture(next);
        if (previous != next) LeaveSettings();
        SyncSelectionUi();

        if (previous is not null && previous != next && previous != _beside && previous.View is { } hidden)
        {
            hidden.Visibility = Visibility.Collapsed;
            _ = SuspendIfIdleAsync(previous);
        }

        if (next is null)
        {
            LayoutSplit();
            UpdateChrome();
            return;
        }

        ShowView(next);
        LayoutSplit();
        UpdateChrome();
    }

    private void ShowView(PanelItem panel)
    {
        WebView2 view = EnsureView(panel);
        view.Visibility = Visibility.Visible;
        if (!panel.Started)
        {
            panel.Started = true;
            _ = StartViewAsync(panel);
        }
        else if (view.CoreWebView2 is { IsSuspended: true } core)
        {
            core.Resume();
        }
    }

    private void SyncSelectionUi()
    {
        foreach (PanelItem panel in AllItems)
        {
            panel.IsSelected = (panel == _shown || panel == _beside) && !_settingsShown;
            panel.IsBeside = panel == _beside;
            panel.InSplit = _beside is not null && (panel == _shown || panel == _beside);
            panel.CanShowBeside = _shown is not null && panel != _shown && panel != _beside;
        }
        _syncing++;
        TabList.SelectedItem = !_settingsShown && _shown is { Item.IsPinned: false } ? _shown : null;
        _syncing--;
    }

    private WebView2 EnsureView(PanelItem panel)
    {
        if (panel.View is { } existing) return existing;
        var view = new WebView2
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Visibility = Visibility.Collapsed,
        };
        view.GotFocus += (_, _) => OnPageGotFocus(panel);
        PageHost.Children.Insert(0, view);
        _detachClip[panel.Item.Id] = RoundedClip.Attach(PageCard, view);
        panel.View = view;
        return view;
    }

    private static Task<CoreWebView2Environment> EnvironmentAsync() => _environmentTask ??= CreateEnvironmentAsync();

    private async Task EnsureCoreAsync(WebView2 view)
    {
        _environment = await EnvironmentAsync();
        OnEnvironmentReady(_environment);
        if (_isPrivate)
        {
            CoreWebView2ControllerOptions options = _environment.CreateCoreWebView2ControllerOptions();
            options.IsInPrivateModeEnabled = true;
            await view.EnsureCoreWebView2Async(_environment, options);
        }
        else
        {
            await view.EnsureCoreWebView2Async(_environment);
        }
    }

    private static async Task<CoreWebView2Environment> CreateEnvironmentAsync()
    {
        string userData = Path.Combine(AppPaths.GetModuleDirectory(ModuleKey), "WebView2");
        var options = new CoreWebView2EnvironmentOptions { ScrollBarStyle = CoreWebView2ScrollbarStyle.FluentOverlay };
        return await CoreWebView2Environment.CreateWithOptionsAsync(null, userData, options);
    }

    private async Task StartViewAsync(PanelItem panel)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            WebView2 view = panel.View!;
            await EnsureCoreAsync(view);
            EngineZoomKeys.HookAll(WinRT.Interop.WindowNative.GetWindowHandle(this), () => ShownCore, OnPageTyped, OnPageShortcut);
            panel.Generation = _environmentGeneration;
            await RegisterMediaScriptAsync(view.CoreWebView2);
            await RegisterTypedScriptAsync(view.CoreWebView2);
            await RegisterPageRulesAsync(view.CoreWebView2);
            await RegisterScrollRuleAsync(view.CoreWebView2);
            Wire(panel, view.CoreWebView2);
            view.CoreWebView2.Navigate(panel.Item.Url.Length > 0 ? panel.Item.Url : "about:blank");
            DeckleBrowserViewsSource.Log.WebViewReady(clock.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            DeckleBrowserViewsSource.Log.WebViewFailed(ExceptionTypeName.Of(ex), PathRedaction.Redact(ex.Message));
            panel.Loaded.TrySetException(ex);
        }
    }

    private void Wire(PanelItem panel, CoreWebView2 core)
    {
        SecurityWire(panel, core);
        AdblockWire(panel, core);
        PageMenuWire(panel, core);
        if (_app is not null) AppTitleWire(panel, core);
        core.DocumentTitleChanged += (_, _) =>
        {
            BrowserActivity.LabelChanged();
            panel.Item.Title = core.DocumentTitle;
            panel.Title = core.DocumentTitle;
            if (_app is not null) Title = core.DocumentTitle.Length > 0 ? core.DocumentTitle : SiteName.Display(_app);
            if (!_isPrivate) _history.Retitle(core.Source, core.DocumentTitle);
            _session.Touch();
        };
        core.SourceChanged += (_, _) =>
        {
            BrowserActivity.SourceChanged();
            panel.Item.Url = core.Source;
            LoadCachedIcon(panel);
            if (_shown == panel) UpdateChrome();
            _session.Touch();
        };
        core.HistoryChanged += (_, _) =>
        {
            if (_shown == panel) UpdateHistoryButtons();
        };
        core.NavigationCompleted += (_, args) =>
        {
            LastNavigationForReview = (args.IsSuccess, args.HttpStatusCode, args.WebErrorStatus.ToString());
            OnNavigationCompleted(panel, args);
            if (args.IsSuccess && _app is null) ProbeReader(panel, core);
            AdblockNavigationCompleted(panel, core);
            if (args.IsSuccess && !_isPrivate) _history.Record(core.Source, core.DocumentTitle, DateTimeOffset.UtcNow);
            if (_shown == panel) UpdateHistoryButtons();
            panel.Loaded.TrySetResult();
            panel.Navigation?.TrySetResult(args.IsSuccess);
        };
        core.FaviconChanged += (_, _) =>
        {
            BrowserActivity.IconChanged();
            _ = ReadFaviconAsync(panel, core);
        };
        core.IsDocumentPlayingAudioChanged += (_, _) =>
        {
            panel.IsPlaying = core.IsDocumentPlayingAudio;
            OnPlayingChanged(panel);
            if (!panel.IsPlaying && _shown != panel) _ = SuspendIfIdleAsync(panel);
        };
        core.NewWindowRequested += (_, args) => OnNewWindowRequested(panel, args);
        core.ContainsFullScreenElementChanged += (_, _) => OnPageFullScreenChanged(panel, core.ContainsFullScreenElement);
    }

    private async Task SuspendIfIdleAsync(PanelItem panel)
    {
        if (!SuspendsHidden || _app is not null) return;
        if (panel.View?.CoreWebView2 is not { } core || core.IsDocumentPlayingAudio || _shown == panel) return;
        bool suspended = await core.TrySuspendAsync();
        DeckleBrowserViewsSource.Log.PageSuspended(suspended);
        if (_shown == panel && core.IsSuspended) core.Resume();
    }

    private void OnNewWindowRequested(PanelItem opener, CoreWebView2NewWindowRequestedEventArgs args)
    {
        if (!args.IsUserInitiated)
        {
            args.Handled = true;
            return;
        }
        if (_app is not null)
        {
            if (ShowBrowser?.Invoke() is not { } browser)
            {
                args.Handled = true;
                return;
            }
            _ = browser.HandOverWindowAsync(null, args, args.GetDeferral());
            return;
        }
        Windows.Foundation.Deferral deferral = args.GetDeferral();
        _ = HandOverWindowAsync(opener, args, deferral);
    }

    private async Task HandOverWindowAsync(PanelItem? opener, CoreWebView2NewWindowRequestedEventArgs args, Windows.Foundation.Deferral deferral)
    {
        try
        {
            int? at = opener is null ? null : opener.Item.IsPinned ? 0 : IndexOfTab(opener.Item) + 1;
            PanelItem tab = AddTab("about:blank", at, adopt: true);
            await EnsureCoreAsync(tab.View!);
            tab.Generation = _environmentGeneration;
            await RegisterMediaScriptAsync(tab.View.CoreWebView2);
            await RegisterTypedScriptAsync(tab.View.CoreWebView2);
            await RegisterPageRulesAsync(tab.View.CoreWebView2);
            await RegisterScrollRuleAsync(tab.View.CoreWebView2);
            Wire(tab, tab.View.CoreWebView2);
            args.NewWindow = tab.View.CoreWebView2;
            args.Handled = true;
        }
        catch (Exception ex)
        {
            DeckleBrowserViewsSource.Log.WebViewFailed(ExceptionTypeName.Of(ex), PathRedaction.Redact(ex.Message));
            args.Handled = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    private static string FaviconDirectory => Path.Combine(AppPaths.GetModuleDirectory(ModuleKey), "Favicons");

    private static string? FaviconPath(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? Path.Combine(FaviconDirectory, FaviconCache.FileName(uri.IdnHost))
            : null;

    private void LoadCachedIcon(PanelItem panel)
    {
        if (_isPrivate) return;
        if (FaviconPath(panel.Item.Url) is not { } path || !File.Exists(path)) return;
        try { _ = ShowIconAsync(panel, File.ReadAllBytes(path)); }
        catch (IOException) { }
    }

    private async Task ReadFaviconAsync(PanelItem panel, CoreWebView2 core)
    {
        try
        {
            using IRandomAccessStream stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if (stream is null || stream.Size == 0) return;
            var reader = new DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync((uint)stream.Size);
            var bytes = new byte[stream.Size];
            reader.ReadBytes(bytes);

            await ShowIconAsync(panel, bytes);
            if (_app is not null) KeepAppIcon(bytes);
            if (!_isPrivate && FaviconPath(core.Source) is { } path)
            {
                Directory.CreateDirectory(FaviconDirectory);
                await File.WriteAllBytesAsync(path, bytes);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
                                       or ObjectDisposedException or System.Runtime.InteropServices.COMException)
        {
        }
    }

    private static async Task ShowIconAsync(PanelItem panel, byte[] png)
    {
        using var memory = new InMemoryRandomAccessStream();
        await memory.WriteAsync(png.AsBuffer());
        memory.Seek(0);
        var bitmap = new BitmapImage();
        await bitmap.SetSourceAsync(memory);
        panel.Icon = bitmap;
    }

    private void OnPinnedInvoked(ItemsView sender, ItemsViewItemInvokedEventArgs args)
    {
        using var gesture = new GestureScope(BrowserGesture.SelectPinned);
        if (args.InvokedItem is PanelItem panel) SelectItem(panel);
    }

    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing > 0) return;
        using var gesture = new GestureScope(BrowserGesture.SelectTab);
        if (TabList.SelectedItem is PanelItem panel) SelectItem(panel);
    }

    private void OnTabDragCompleted(ListViewBase sender, DragItemsCompletedEventArgs args) =>
        FollowTabOrder(args.Items.OfType<PanelItem>());

    private void FollowTabOrder(IEnumerable<PanelItem> moved)
    {
        using var gesture = new GestureScope(BrowserGesture.ReorderTab);
        foreach (PanelItem panel in moved) _session.Move(panel.Item.Id, _tabItems.IndexOf(panel));
        SyncSelectionUi();
    }

    private void OnNewTabClick(object sender, RoutedEventArgs e) => NewTab();

    private void CloseShownTab()
    {
        using var gesture = new GestureScope(BrowserGesture.CloseTab);
        if (_shown is not { } shown) return;
        if (!shown.Item.IsPinned) CloseItem(shown);
        else ClosePinned(shown);
    }

    private void ClosePinned(PanelItem panel)
    {
        BrowserItem site = panel.Item;
        if (PinnedClose.Decide(site.Url, site.PinnedAddress) == PinnedCloseAction.GoToPinnedAddress)
        {
            panel.View?.CoreWebView2?.Navigate(site.PinnedAddress);
            return;
        }

        site.Url = site.PinnedAddress;
        PanelItem? partner = DissolveSplitOf(panel);
        _session.Deselect(site.Id);
        if (partner is not null) _session.Select(partner.Item.Id);
        ForgetMedia(panel);
        DisposeView(panel);
        panel.Started = false;
        panel.IsPlaying = false;
        panel.Notice = PageNotice.None;
        panel.Navigation = null;
        panel.Loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ApplySelection();
    }

    private void NewTab()
    {
        using var gesture = new GestureScope(BrowserGesture.NewTab);
        AddTab("about:blank");
        if (AddressRow.Visibility == Visibility.Visible) AddressBox.Focus(FocusState.Programmatic);
    }

    private void OnPinClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.PinTab);
        if (((FrameworkElement)sender).Tag is PanelItem panel) PinItem(panel);
    }

    private void OnUnpinClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.UnpinTab);
        if (((FrameworkElement)sender).Tag is PanelItem panel) UnpinItem(panel);
    }

    private void OnCloseTabClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.CloseTab);
        if (((FrameworkElement)sender).Tag is PanelItem panel) CloseItem(panel);
    }

    private void OnTabPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is PanelItem panel) panel.IsHovered = true;
    }

    private void OnTabPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is PanelItem panel) panel.IsHovered = false;
    }

    private void OnTabPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (element.DataContext is PanelItem panel
            && e.GetCurrentPoint(element).Properties.IsMiddleButtonPressed)
        {
            e.Handled = true;
            CloseByMiddleClick(panel);
        }
    }

    private void CloseByMiddleClick(PanelItem panel)
    {
        using var gesture = new GestureScope(BrowserGesture.CloseTabMiddleClick);
        CloseItem(panel);
    }

    private CoreWebView2? ShownCore => _shown?.View?.CoreWebView2;

    private void UpdateChrome()
    {
        _current = _shown is not null && Uri.TryCreate(_shown.Item.Url, UriKind.Absolute, out Uri? uri) ? uri : null;
        if (!AddressFocused) AddressBox.Text = AddressText();
        UpdateSiteButton();
        SiteSettingsButton.IsEnabled = SiteName.Display(_current).Length > 0;
        UpdateNotice();
        UpdateReaderButton();
        UpdateHistoryButtons();
    }

    private void UpdateHistoryButtons()
    {
        BackButton.IsEnabled = ShownCore?.CanGoBack == true;
        ForwardButton.IsEnabled = ShownCore?.CanGoForward == true;
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => GoBack();

    private void GoBack()
    {
        using var gesture = new GestureScope(BrowserGesture.Back);
        if (_shown is { Reader: ReaderState.Reading } reading && ShownCore is { } readingCore) LeaveReader(reading, readingCore);
        else if (ShownCore?.CanGoBack == true) ShownCore.GoBack();
    }

    private void OnForwardClick(object sender, RoutedEventArgs e) => GoForward();

    private void GoForward()
    {
        using var gesture = new GestureScope(BrowserGesture.Forward);
        if (ShownCore?.CanGoForward == true) ShownCore.GoForward();
    }

    private void OnReloadClick(object sender, RoutedEventArgs e) => ReloadShown();

    private void ReloadShown()
    {
        using var gesture = new GestureScope(BrowserGesture.Reload);
        if (_shown is { Notice: PageNotice.Crashed } crashed) ReloadAfterCrash(crashed);
        else ShownCore?.Reload();
    }

    private TextBox? AddressInner => FindAll<TextBox>(AddressBox).FirstOrDefault();

    private bool AddressFocused => AddressInner is { FocusState: not FocusState.Unfocused };

    private void OnAddressGotFocus(object sender, RoutedEventArgs e)
    {
        AddressBox.Text = _current is { } uri && uri.AbsoluteUri != "about:blank" ? uri.AbsoluteUri : "";
        AddressInner?.SelectAll();
    }

    private void OnAddressLostFocus(object sender, RoutedEventArgs e)
    {
        AddressBox.Text = AddressText();
        AddressBox.ItemsSource = null;
    }

    private string AddressText()
    {
        string domain = SiteName.Display(_current);
        return domain.Length > 0 && SiteName.IsNotSecure(_current)
            ? $"{BrowserText.Get("Not_Secure")} \u00b7 {domain}"
            : domain;
    }

    private void OnAddressKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CancelAddress();
        }
    }

    private void OnAddressTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) UpdateSuggestions(sender.Text);
    }

    private void UpdateSuggestions(string typed)
    {
        BrowserActivity.SuggestionsMade();
        AddressBox.ItemsSource = _history.Suggest(typed).Select(s => new SuggestionLine(s)).ToList();
    }

    private void OnAddressQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        CommitAddress(args.ChosenSuggestion as SuggestionLine);

    private void CommitAddress(SuggestionLine? chosen = null)
    {
        using var gesture = new GestureScope(chosen is null ? BrowserGesture.AddressCommit : BrowserGesture.AddressSuggestionChosen);
        Uri? target = chosen is not null ? new Uri(chosen.Url) : AddressInput.Resolve(AddressBox.Text, _engines);
        if (target is not null && _shown is not null)
        {
            if (ShownCore is { } core) core.Navigate(target.AbsoluteUri);
            else _shown.Item.Url = target.AbsoluteUri;
        }
        else
        {
            gesture.Outcome = "refused";
        }
        _shown?.View?.Focus(FocusState.Programmatic);
    }

    private void CancelAddress()
    {
        using var gesture = new GestureScope(BrowserGesture.AddressCancel);
        _shown?.View?.Focus(FocusState.Programmatic);
    }

    private void SaveHistory()
    {
        if (!KeepsSession) return;
        try { HistoryStore.Save(_history, _historyPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleBrowserViewsSource.Log.SessionSaveFailed(ExceptionTypeName.Of(ex));
        }
    }

    public void SaveSession()
    {
        if (!KeepsSession) return;
        try { SessionStore.Save(_session, _sessionPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleBrowserViewsSource.Log.SessionSaveFailed(ExceptionTypeName.Of(ex));
        }
    }

    public FrameworkElement ContentRoot => (FrameworkElement)Content;

    public void SetPaneOpen(bool open) => _pane.SetOpen(open);

    public BrowserSession Session => _session;

    public string SessionPath => _sessionPath;

    public bool SuspendsHidden { get; set; } = true;

    public int SuspendedCount => AllItems.Count(p => p.View?.CoreWebView2 is { IsSuspended: true });

    public async Task SuspendHiddenAsync()
    {
        foreach (PanelItem panel in AllItems.Where(p => p != _shown).ToList())
        {
            if (panel.View?.CoreWebView2 is { IsDocumentPlayingAudio: false } core) await core.TrySuspendAsync();
        }
    }

    public async Task<Guid> OpenTabAsync(Uri uri)
    {
        PanelItem panel = AddTab(uri.AbsoluteUri);
        await panel.Loaded.Task;
        return panel.Item.Id;
    }

    public void CloseTab(Guid id)
    {
        if (_byId.TryGetValue(id, out PanelItem? panel)) CloseItem(panel);
    }

    public void PinTab(Guid id)
    {
        if (_byId.TryGetValue(id, out PanelItem? panel)) PinItem(panel);
    }

    public async Task SelectAsync(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return;
        SelectItem(panel);
        await panel.Loaded.Task;
    }

    public async Task<double> WakeAsync(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel)) return -1;
        var clock = Stopwatch.StartNew();
        SelectItem(panel);
        await panel.Loaded.Task;
        await panel.View!.CoreWebView2.ExecuteScriptAsync("1");
        return clock.Elapsed.TotalMilliseconds;
    }

    public async Task<string> ExecuteScriptAsync(string script)
    {
        PanelItem panel = _shown ?? throw new InvalidOperationException("No page is shown.");
        await panel.Loaded.Task;
        return await panel.View!.CoreWebView2.ExecuteScriptAsync(script);
    }

    public (bool IsSuccess, int HttpStatusCode, string WebErrorStatus) LastNavigationForReview { get; private set; }

    public async Task<bool> NavigateAsync(Uri uri)
    {
        PanelItem panel = _shown ?? throw new InvalidOperationException("No page is shown.");
        await panel.Loaded.Task;
        panel.Navigation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        panel.View!.CoreWebView2.Navigate(uri.AbsoluteUri);
        return await panel.Navigation.Task;
    }

    public async Task CapturePagePreviewAsync(Stream png)
    {
        PanelItem panel = _shown ?? throw new InvalidOperationException("No page is shown.");
        await panel.Loaded.Task;
        await panel.View!.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, png.AsRandomAccessStream());
    }

    public async Task<(int Processes, long PrivateBytes)> MeasureWebViewMemoryAsync()
    {
        CoreWebView2Environment environment = await EnvironmentAsync();
        var infos = environment.GetProcessInfos();
        long bytes = 0;
        int count = 0;
        foreach (CoreWebView2ProcessInfo info in infos)
        {
            try
            {
                using Process process = Process.GetProcessById(info.ProcessId);
                bytes += process.PrivateMemorySize64;
                count++;
            }
            catch (ArgumentException)
            {
            }
        }
        return (count, bytes);
    }

    public void ShowAndActivate()
    {
        if (AppWindow.Presenter is OverlappedPresenter op && op.State == OverlappedPresenterState.Minimized)
            op.Restore();

        AppWindow.Show();
        Activate();
        NativeMethods.SetForegroundWindow(_hwnd);
        WindowingProbe.EmitWindowPositioned(_hwnd, "browser", "Center");
    }
}
