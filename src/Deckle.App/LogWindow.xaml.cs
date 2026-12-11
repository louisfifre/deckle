using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Automation;
using System.Collections.ObjectModel;
using System.Diagnostics.Tracing;
using System.Text;
using Windows.Storage;
using Windows.Storage.Pickers;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Data;
using WinRT.Interop;
using Deckle.App;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Diagnostics.Logging.Ui.Collections;
using Deckle.Shell;
using Deckle.Shell.WindowChrome;
using Deckle.Localization;

namespace Deckle.App;

public sealed partial class LogWindow : Window, ILogWindowSink
{
    private readonly Queue<LogEntry> _entries = new();
    private readonly RangeObservableCollection<LogEntry> _visible = new();
    private readonly IntPtr _hwnd;
    private bool _isVisible;

    public Action? OnShowSettingsRequested { get; set; }

    private BitmapImage? _iconIdle;
    private BitmapImage? _iconRecording;

    private ScrollViewer? _listScrollViewer;
    private bool _autoScrollPending;

    private readonly LogAutoScroll _autoScroll = new();
    private bool _scrollObserverAttached;

    private readonly LogFilterSelection _filterSelection = LogWindowFilterSession.Selection;
    private string _currentSearch = "";
    private bool _isRecording;

    private DispatcherTimer? _searchDebounce;

    private const double SearchCollapseThreshold = 520.0;

    private const double ToolbarCompactWidth = 880.0;
    private bool _isSearchNarrow;

    public LogWindow()
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);

        LogItems.ItemsSource = _visible;
        LogItems.Loaded += (_, _) => AttachScrollObserver();
        FilterBar.Selection = _filterSelection;
        DetailToggle.IsChecked = _filterSelection.ShowDetail;
        UpdateDetailNotice();
        UpdateCopyCommand();

        LoadAppIcons();
        AppTitleBarIcon.ImageSource = _iconIdle;
        IconAssets.ApplyToWindow(AppWindow);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Tall;

        // The control stamps its caption padding in physical pixels, inflating the reserve above 100% scale (upstream bug)
        CaptionInsetCorrection.Attach(AppTitleBar, AppWindow);

        SystemBackdrop = new MicaBackdrop();

        Title = Loc.Get("LogWindow_WindowTitle");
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
        presenter.PreferredMinimumHeight = (int)(300 * dpiScale);
        AppWindow.SetPresenter(presenter);

        Closed += (_, _) =>
        {
            _isVisible = false;
            FilterBar.Detach();
        };

        SizeChanged += OnWindowSizeChanged;

        if (Content is FrameworkElement root)
        {
            _lastTheme = root.ActualTheme;
            root.ActualThemeChanged += OnRootActualThemeChanged;
        }
    }

    public void ShowAndActivate()
    {
        _isVisible = true;

        if (AppWindow.Presenter is OverlappedPresenter op &&
            op.State == OverlappedPresenterState.Minimized)
        {
            op.Restore();
        }

        AppWindow.Show();
        this.Activate();

        NativeMethods.SetForegroundWindow(_hwnd);

        WindowingProbe.EmitWindowPositioned(_hwnd, "log", "Center");
    }

    private ScrollViewer? GetListViewScrollViewer()
    {
        if (_listScrollViewer is not null) return _listScrollViewer;
        _listScrollViewer = FindDescendant<ScrollViewer>(LogItems);
        return _listScrollViewer;
    }

    private void AttachScrollObserver()
    {
        if (_scrollObserverAttached) return;
        ScrollViewer? viewer = GetListViewScrollViewer();
        if (viewer is null) return;

        _scrollObserverAttached = true;
        viewer.ViewChanged += (_, _) =>
        {
            if (_autoScroll.Observe(viewer.VerticalOffset, viewer.ScrollableHeight, viewer.ExtentHeight))
                AutoScrollToggle.IsChecked = _autoScroll.IsFollowing;
        };
    }

    private void OnAutoScrollToggleClick(object sender, RoutedEventArgs e)
    {
        bool following = AutoScrollToggle.IsChecked == true;
        _autoScroll.SetFollowing(following);
        if (following && _isVisible) RequestScrollToBottom();
    }

    private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T found) return found;
            var result = FindDescendant<T>(child);
            if (result is not null) return result;
        }
        return null;
    }

    private void OnClearClick(object sender, RoutedEventArgs e) => ClearAll();

    private void OnSettingsButtonClick(object sender, RoutedEventArgs e)
        => OnShowSettingsRequested?.Invoke();

    private void OnWrapToggleClick(object sender, RoutedEventArgs e)
    {
        bool wrap = WrapToggle.IsChecked == true;
        string key = wrap ? "WrapSelector" : "NoWrapSelector";
        LogItems.ItemTemplateSelector = (DataTemplateSelector)RootGrid.Resources[key];

        ScrollViewer.SetHorizontalScrollBarVisibility(LogItems,
            wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto);
    }

    private void OnFilterChanged(object sender, EventArgs e) => ApplyFilter();

    private void OnDetailToggleClick(object sender, RoutedEventArgs e)
        => _filterSelection.ShowDetail = DetailToggle.IsChecked == true;

    internal void SetDetailShownForCapture(bool shown)
    {
        DetailToggle.IsChecked = shown;
        _filterSelection.ShowDetail = shown;
        ApplyFilter();
    }

    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        _currentSearch = sender.Text ?? "";

        if (_searchDebounce is null)
        {
            _searchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            _searchDebounce.Tick += (_, _) => { _searchDebounce!.Stop(); ApplyFilter(); };
        }
        _searchDebounce.Stop();
        _searchDebounce.Start();
    }
}
