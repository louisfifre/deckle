using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Shell.WindowChrome;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WinRT.Interop;

namespace Deckle.Movies.Views;

public sealed partial class MoviesWindow : Window
{
    private readonly nint _hwnd;
    private readonly NavigationPane _pane;

    public MoviesWindow(string moduleDirectory)
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);
        Store = new FilmFolderStore(moduleDirectory);
        Library = new FilmLibrary();

        ApplyChrome();
        ApplyLabels();

        _pane = NavigationPane.Attach(Nav, windowKey: "movies", openAtFirst: true);
        PageFrame.Navigated += OnPageNavigated;
        SyncFolderItems();

        ShowAllFilms(fromPane: true);
    }

    public void ShowAndActivate()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } op) op.Restore();
        AppWindow.Show();
        Activate();
        NativeMethods.SetForegroundWindow(_hwnd);
        WindowingProbe.EmitWindowPositioned(_hwnd, "movies", "Center");
    }

    private void ApplyChrome()
    {
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        CaptionInsetCorrection.Attach(AppTitleBar, AppWindow);
        SystemBackdrop = new MicaBackdrop();

        if (IconAssets.ResolvePath(recording: false) is { } ico) AppWindow.SetIcon(ico);
        if (IconAssets.ResolveImagePath(recording: false) is { } png)
            AppTitleBar.IconSource = new ImageIconSource { ImageSource = new BitmapImage(new Uri(png)) };

        double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Min((int)(1280 * scale), work.Width),
            Math.Min((int)(800 * scale), work.Height)));

        var presenter = OverlappedPresenter.Create();
        presenter.PreferredMinimumWidth = (int)(640 * scale);
        presenter.PreferredMinimumHeight = (int)(480 * scale);
        AppWindow.SetPresenter(presenter);
    }

    private void ApplyLabels()
    {
        AutomationProperties.SetName(Nav, MoviesText.Get("Pane_Label"));
        AllFilmsItem.Content = MoviesText.Get("Nav_AllFilms");
        AddFolderItem.Content = MoviesText.Get("Folders_AddMenu");
    }

    private void OnPaneToggleRequested(TitleBar sender, object args) => _pane.Toggle();
}
