using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Shell.WindowChrome;
using Deckle.Localization;

namespace Deckle.Settings;

public sealed partial class SettingsWindow : Window
{
    private readonly IntPtr _hwnd;
    private readonly NavigationPane _pane;

    public Action? OnShowLogsRequested { get; set; }

    private readonly List<NavigationViewItem> _moduleNavItems = new();

    public SettingsWindow()
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);
        InstallFocusDismiss();

        SetRecordingState(false);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;

        // The title bar control stamps caption padding in physical pixels (upstream px/DIP bug), inflating the reserve above 100%.
        CaptionInsetCorrection.Attach(AppTitleBar, AppWindow);

        SystemBackdrop = new MicaBackdrop();

        InitializeSearch();

        _pane = NavigationPane.Attach(Nav, windowKey: "settings");

        BuildModuleNavItems();
        SettingsModuleRegistry.Changed += OnModulesChanged;
        this.Closed += (_, _) => SettingsModuleRegistry.Changed -= OnModulesChanged;

        SettingsNavigation.BreadcrumbFor = ResolveBreadcrumb;

        InitializeSubpages();

        Nav.SelectedItem = Nav.MenuItems[0];

        Title = Loc.Get("Settings_WindowTitle");
        AppTitleBar.Subtitle = SettingsHost.GetAppStage?.Invoke() ?? "";
        double dpiScale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Min((int)(960 * dpiScale), workArea.Width),
            Math.Min((int)(1440 * dpiScale), workArea.Height)));

        var presenter = OverlappedPresenter.Create();
        presenter.IsMinimizable = true;
        presenter.IsMaximizable = true;
        presenter.IsResizable   = true;
        presenter.PreferredMinimumWidth  = (int)(400 * dpiScale);
        presenter.PreferredMinimumHeight = (int)(400 * dpiScale);
        AppWindow.SetPresenter(presenter);

        if (Content is FrameworkElement root)
        {
            _lastTheme = root.ActualTheme;
            root.ActualThemeChanged += OnRootActualThemeChanged;
        }
    }

    private ElementTheme _lastTheme;

    private void OnRootActualThemeChanged(FrameworkElement sender, object args)
    {
        RefreshCollapsedNodeHighlight();

        var to = sender.ActualTheme;
        if (to == _lastTheme) return;
        string source = ThemeRequestSourceProbe.Consume() ?? "system";
        DeckleThemeSource.Log.ThemeChanged(
            "settings", _lastTheme.ToString(), to.ToString(), source);
        _lastTheme = to;
    }

    public void SetRecordingState(bool isRecording)
    {
        if (DispatcherQueue.HasThreadAccess) ApplyRecordingState(isRecording);
        else DispatcherQueue.TryEnqueueObserved(
            operation: "engine-state-sync", caller: "settings-window",
            callback: () => ApplyRecordingState(isRecording),
            rejectSource: "SETTINGS", rejectWhat: "recording state sync");
    }

    private void ApplyRecordingState(bool isRecording)
    {
        string? icoPath = IconAssets.ResolvePath(isRecording);
        if (icoPath is not null) AppWindow.SetIcon(icoPath);

        string? pngPath = IconAssets.ResolveImagePath(isRecording);
        if (pngPath is not null)
            AppTitleBar.IconSource = new ImageIconSource { ImageSource = new BitmapImage(new Uri(pngPath)) };
    }

    private void BuildModuleNavItems()
    {
        foreach (NavigationViewItem old in _moduleNavItems)
        {
            Nav.MenuItems.Remove(old);
            Nav.FooterMenuItems.Remove(old);
        }
        _moduleNavItems.Clear();

        int mainInsertAt = Nav.MenuItems.Count;
        int headerInsertAt = 0;
        var parents = new Dictionary<string, NavigationViewItem>();

        foreach (SettingsModuleDescriptor module in SettingsModuleRegistry.Modules)
        {
            if (module.ParentId is not null) continue;

            var item = new NavigationViewItem
            {
                Content = Loc.GetFrom(module.OwningAssembly, module.LabelKey),
                Tag = module.PageTag,
                Icon = new FontIcon { Glyph = module.Glyph },
            };

            switch (module.Tier)
            {
                case SettingsNavTier.Header:
                    Nav.MenuItems.Insert(headerInsertAt, item);
                    headerInsertAt++;
                    mainInsertAt++;
                    break;
                case SettingsNavTier.Footer:
                    Nav.FooterMenuItems.Add(item);
                    break;
                default:
                    Nav.MenuItems.Insert(mainInsertAt, item);
                    mainInsertAt++;
                    break;
            }
            _moduleNavItems.Add(item);
            parents[module.Id] = item;
        }

        foreach (SettingsModuleDescriptor module in SettingsModuleRegistry.Modules)
        {
            if (module.ParentId is null) continue;
            if (!parents.TryGetValue(module.ParentId, out NavigationViewItem? parent))
            {
                DeckleSettingsSource.Log.SettingsModuleParentMissing(module.Id, module.ParentId);
                continue;
            }

            if (parent.Tag is string parentTag)
            {
                parent.MenuItems.Add(new NavigationViewItem
                {
                    Content = Loc.GetFrom("Deckle.Settings", "SettingsNavGeneral/Content"),
                    Tag = parentTag,
                });
                parent.Tag = null;
                parent.SelectsOnInvoked = false;
            }

            parent.MenuItems.Add(new NavigationViewItem
            {
                Content = Loc.GetFrom(module.OwningAssembly, module.LabelKey),
                Tag = module.PageTag,
            });
            parent.IsExpanded = true;
        }

        NavigationPane.FitToLabels(Nav);
        RefreshCollapsedNodeHighlight();
    }

    // NavigationView has no "child selected" state: a collapsed parent only gets the selection pill, so set its Background.
    private ResourceDictionary? _railBrushes;
    private Windows.UI.ViewManagement.AccessibilitySettings? _accessibility;

    private Brush ResolveCollapsedNodeBrush()
    {
        _railBrushes ??= new ResourceDictionary
        {
            Source = new Uri("ms-appx:///Deckle.Settings/Themes/RailBrushes.xaml"),
        };
        _accessibility ??= new Windows.UI.ViewManagement.AccessibilitySettings();
        string themeKey = _accessibility.HighContrast ? "HighContrast"
            : RootGrid.ActualTheme == ElementTheme.Light ? "Light"
            : "Default";
        var themeDictionary = (ResourceDictionary)_railBrushes.ThemeDictionaries[themeKey];
        return (Brush)themeDictionary["DeckleRailChildSelectedBackground"];
    }

    private void RefreshCollapsedNodeHighlight()
    {
        Brush? brush = null;
        foreach (var parent in Nav.MenuItems.Concat(Nav.FooterMenuItems).OfType<NavigationViewItem>())
        {
            if (parent.MenuItems.Count == 0) continue;

            bool holdsSelection = !parent.IsExpanded
                && parent.MenuItems.Any(child => ReferenceEquals(child, Nav.SelectedItem));
            if (holdsSelection)
                parent.Background = brush ??= ResolveCollapsedNodeBrush();
            else
                parent.ClearValue(Control.BackgroundProperty);
        }
    }

    private void OnNavCollapsed(NavigationView sender, NavigationViewItemCollapsedEventArgs args)
    {
        RefreshCollapsedNodeHighlight();
    }

    private void OnNavExpanding(NavigationView sender, NavigationViewItemExpandingEventArgs args)
    {
        args.ExpandingItemContainer?.ClearValue(Control.BackgroundProperty);
    }

    private static IReadOnlyList<SettingsBreadcrumbSegment>? ResolveBreadcrumb(Type pageType)
    {
        string general = Loc.GetFrom("Deckle.Settings", "SettingsNavGeneral/Content");
        if (pageType == typeof(HomePage))
            return [new(Loc.GetFrom("Deckle.Settings", "SettingsNavHome/Content"), null)];
        if (pageType == typeof(GeneralPage))
            return [new(general, null)];
        if (pageType == typeof(HotkeysPage))
            return [new(Loc.GetFrom("Deckle.Settings", "SettingsNavHotkeys/Content"), null)];

        IReadOnlyList<SettingsModuleDescriptor> modules = SettingsModuleRegistry.Modules;
        SettingsModuleDescriptor? self = modules.FirstOrDefault(m => Type.GetType(m.PageTag) == pageType);
        if (self is null) return null;

        static string Label(SettingsModuleDescriptor m) => Loc.GetFrom(m.OwningAssembly, m.LabelKey);

        if (self.ParentId is not null)
        {
            SettingsModuleDescriptor? parent = modules.FirstOrDefault(m => m.Id == self.ParentId);
            return parent is null
                ? [new(Label(self), null)]
                : [new(Label(parent), parent.PageTag), new(Label(self), null)];
        }

        return [new(Label(self), null)];
    }

    private void OnModulesChanged()
    {
        DispatcherQueue.TryEnqueueObserved(
            operation: "ui-update", caller: "settings-window-modules",
            callback: BuildModuleNavItems,
            rejectSource: "SETTINGS", rejectWhat: "module nav rebuild");
    }

    public void ShowAndActivate(string? pageTag = null)
    {
        if (AppWindow.Presenter is OverlappedPresenter op &&
            op.State == OverlappedPresenterState.Minimized)
        {
            op.Restore();
        }

        if (pageTag is not null)
            SelectPage(pageTag);

        AppWindow.Show();
        this.Activate();
        NativeMethods.SetForegroundWindow(_hwnd);

        WindowingProbe.EmitWindowPositioned(_hwnd, "settings", "Center");
    }

    public void SelectPage(string pageTag)
    {
        NavigationViewItem? item = FindNavItem(pageTag);
        if (item is null) return;
        if (ReferenceEquals(item, Nav.SelectedItem))
        {
            ReturnToRailPage();
            return;
        }
        ExpandAncestorsOf(item);
        Nav.SelectedItem = item;
    }

    private void ExpandAncestorsOf(NavigationViewItem target)
    {
        foreach (var parent in Nav.MenuItems.OfType<NavigationViewItem>())
            if (parent.MenuItems.OfType<NavigationViewItem>().Any(child => ReferenceEquals(child, target)))
                parent.IsExpanded = true;
    }

    private void OnTitleBarPaneToggleRequested(TitleBar sender, object args) => _pane.Toggle();

    private void OnLogsButtonClick(object sender, RoutedEventArgs e)
    {
        DeckleSettingsSource.Log.OpenLogsFromFooter();
        OnShowLogsRequested?.Invoke();
    }

    private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        DeckleSettingsSource.Log.NavSelectionChanged((args.SelectedItem as NavigationViewItem)?.Content?.ToString() ?? "");

        RefreshCollapsedNodeHighlight();

        if (args.SelectedItem is not NavigationViewItem item)
        {
            DeckleSettingsSource.Log.NavSelectionIgnored("not-navview-item");
            return;
        }
        if (item.Tag is not string tag)
        {
            DeckleSettingsSource.Log.NavImpossibleNoTag();
            DeckleSettingsSource.Log.NavImpossibleNoTagDetail(item.Content?.ToString() ?? "");
            return;
        }

        var pageType = Type.GetType(tag);
        if (pageType is null)
        {
            DeckleSettingsSource.Log.NavFailedTypeNotFound();
            DeckleSettingsSource.Log.NavFailedTypeNotFoundDetail(tag);
            return;
        }

        if (PageFrame.CurrentSourcePageType == pageType)
        {
            DeckleSettingsSource.Log.NavSkippedAlreadyCurrent(pageType.Name);
            return;
        }

        DeckleSettingsSource.Log.NavStartedDetail(pageType.Name);
        DeckleSettingsSource.NavClock.Restart();
        try
        {
            NavigationTransitionInfo transition = _suppressPageTransition
                ? new SuppressNavigationTransitionInfo()
                : new EntranceNavigationTransitionInfo();
            bool ok = PageFrame.Navigate(pageType, null, transition);
            if (!ok)
            {
                DeckleSettingsSource.Log.NavFailedFrameRejected();
                DeckleSettingsSource.Log.NavFailedFrameRejectedDetail(pageType.Name);
            }
            else
            {
                DeckleSettingsSource.Log.NavCompletedDetail(
                    pageType.Name, DeckleSettingsSource.NavClock.ElapsedMilliseconds);
                ReportPageReadyOnFirstLoad(pageType.Name);
            }
        }
        catch (Exception ex)
        {
            DeckleSettingsSource.Log.NavFailedThrew(pageType.Name, ExceptionTypeName.Of(ex), ex.Message);
            DeckleSettingsSource.Log.NavStackTrace(ex.StackTrace ?? "(no stack)");
        }
    }

    private void ReportPageReadyOnFirstLoad(string pageName)
    {
        if (PageFrame.Content is not FrameworkElement page) return;

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            page.Loaded -= OnLoaded;
            DeckleSettingsSource.Log.PageReady(pageName, DeckleSettingsSource.NavClock.ElapsedMilliseconds);
        }

        page.Loaded += OnLoaded;
    }
}
