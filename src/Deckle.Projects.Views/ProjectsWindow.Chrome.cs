using Deckle.Core;
using Deckle.Shell;
using Deckle.Shell.WindowChrome;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Deckle.Projects.Views;

public sealed partial class ProjectsWindow
{
    private const int InitialWidth = 1280;
    private const int InitialHeight = 900;

    private const int MinimumWidth = 720;
    private const int MinimumHeight = 480;

    private void ApplyChrome()
    {
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        CaptionInsetCorrection.Attach(AppTitleBar, AppWindow);
        SystemBackdrop = new MicaBackdrop();

        if (IconAssets.ResolvePath(recording: false) is { } ico) AppWindow.SetIcon(ico);
        if (IconAssets.ResolveImagePath(recording: false) is { } png)
            AppTitleBar.IconSource = new ImageIconSource { ImageSource = new BitmapImage(new Uri(png)) };

        double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Min((int)(InitialWidth * scale), work.Width),
            Math.Min((int)(InitialHeight * scale), work.Height)));

        var presenter = OverlappedPresenter.Create();
        presenter.PreferredMinimumWidth = (int)(MinimumWidth * scale);
        presenter.PreferredMinimumHeight = (int)(MinimumHeight * scale);
        AppWindow.SetPresenter(presenter);
    }

    private void UpdateChrome()
    {
        bool empty = _workspace.Store.HoldsNothing();
        AppTitleBar.IsPaneToggleButtonVisible = !empty;
        AppTitleBar.IsBackButtonVisible = _history.CanGoBack && _history.Current is not ProjectsTarget.Home;
        Nav.IsPaneVisible = !empty;
    }
}
