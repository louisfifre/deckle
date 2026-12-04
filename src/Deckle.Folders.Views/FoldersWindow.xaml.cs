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

// ── Deckle Folders window ────────────────────────────────────────────────────────
//
// One window through which the person looks at the folders they added, with
// several tools (spec, Intention). This file holds the window's chrome and
// lifetime; the place and its history, the tools, the added folders and what
// the self-check drives each have their partial file beside it.
//
// The window works in its module's own data folder, handed in by the app:
// the added folders persist there and nowhere else.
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
        // Open the first time (boards 24/11, A2), then as the user left it
        // (specs/navigation-pane/deckle-navigation-pane.md). Attached before the items, which
        // read whether the pane is open.
        _pane = NavigationPane.Attach(Nav, windowKey: "folders", openAtFirst: true);
        HookFolderTree();
        SyncFolderItems();
        // The icon provider's shell threads end with the window.
        Closed += (_, _) => _icons.Dispose();

        // The window opens at Home, with or without added folders.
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
        // Tall: the caption buttons take the full height of the one row
        // (spec, Window), 48 px as in File Explorer.
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        CaptionInsetCorrection.Attach(AppTitleBar, AppWindow);
        SystemBackdrop = new MicaBackdrop();

        if (IconAssets.ResolvePath(recording: false) is { } ico) AppWindow.SetIcon(ico);
        if (IconAssets.ResolveImagePath(recording: false) is { } png)
            AppTitleBar.IconSource = new ImageIconSource { ImageSource = new BitmapImage(new Uri(png)) };

        // The size the boards are drawn at, in DIPs; window sizes are physical
        // pixels, so scaled, and clamped to the work area.
        double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Min((int)(1280 * scale), work.Width),
            Math.Min((int)(800 * scale), work.Height)));

        var presenter = OverlappedPresenter.Create();
        // The narrowest layout is the narrow one (FoldersWindow.Widths.cs), down
        // to 500 DIPs, about as narrow as File Explorer goes: the pane minimal,
        // the bar's buttons as glyphs, Back and Up, the path folded by its own
        // "...", and the details panel closed or laid over the content.
        presenter.PreferredMinimumWidth = (int)(500 * scale);
        presenter.PreferredMinimumHeight = (int)(480 * scale);
        AppWindow.SetPresenter(presenter);
    }

    // Tooltips and accessible names read from the catalog: an icon-only
    // button says what it does on hover and to a screen reader.
    private void ApplyLabels()
    {
        Label(BackButton, "Nav_Back");
        Label(ForwardButton, "Nav_Forward");
        Label(UpButton, "Nav_Up");
        // The active tool may say what Refresh does for it (FoldersWindow.Tools.cs).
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
