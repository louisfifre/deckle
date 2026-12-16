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

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow : Window
{
    private readonly nint _hwnd;
    private readonly NavigationPane _pane;

    public FoldersWindow(string moduleDirectory)
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);
        _folders = new AddedFolderStore(moduleDirectory);

        ApplyChrome();
        ApplyLabels();
        Address.Folders = _folders;
        Address.NavigateRequested += place => _ = NavigateTo(place);
        Address.IconChosen += OnFolderIconChosen;

        BuildToolButtons();
        WireContentBar();
        _pane = NavigationPane.Attach(Nav, windowKey: "folders", openAtFirst: true);
        HookFolderTree();
        SyncFolderItems();
        Closed += (_, _) => _icons.Dispose();

        NavigateHome();
    }

    public void ShowAndActivate()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } op) op.Restore();
        AppWindow.Show();
        Activate();
        NativeMethods.SetForegroundWindow(_hwnd);
        WindowingProbe.EmitWindowPositioned(_hwnd, "folders", "Center");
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
        presenter.PreferredMinimumWidth = (int)(500 * scale);
        presenter.PreferredMinimumHeight = (int)(480 * scale);
        AppWindow.SetPresenter(presenter);
    }

    private void ApplyLabels()
    {
        Label(BackButton, "Nav_Back");
        Label(ForwardButton, "Nav_Forward");
        Label(UpButton, "Nav_Up");
        SetRefreshLabel(null);
        Label(SearchButton, "Search");
        Label(TopRowMore, "TopRow_More");
        ToolTipService.SetToolTip(DetailsToggle, FoldersText.Get("Details_Toggle_Tip"));
        AutomationProperties.SetName(DetailsToggle, FoldersText.Get("Details_Toggle"));
        AutomationProperties.SetName(ToolButtons, FoldersText.Get("Tools_Group"));
        AutomationProperties.SetName(DetailsPanel, FoldersText.Get("Details_Panel"));
        AutomationProperties.SetName(Nav, FoldersText.Get("Folders_Pane"));
        HomeItem.Content = FoldersText.Get("Nav_Home");
        AddItem.Content = FoldersText.Get("Folders_AddMenu");
        Label(AddButton, "Folders_AddMenu");
        EmptyAddLabel.Text = FoldersText.Get("Folders_Add");
    }

    private static void Label(FrameworkElement element, string key)
    {
        string text = FoldersText.Get(key);
        ToolTipService.SetToolTip(element, text);
        AutomationProperties.SetName(element, text);
    }

    private void OnPaneToggleRequested(TitleBar sender, object args) => _pane.Toggle();
}
