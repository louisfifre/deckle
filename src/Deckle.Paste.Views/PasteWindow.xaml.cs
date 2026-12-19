using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace Deckle.Paste.Views;

public sealed partial class PasteWindow : Window
{
    private const int WidthDip = 320;
    private const int HeightDip = 260;

    private readonly nint _hwnd;

    public PasteWindow(string dataDirectory)
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);
        _folderStore = new PasteFolderStore(dataDirectory);

        ApplyChrome();
        ApplyLabels();
        AttachDrag();
        AttachList();
        ShowFolder();

        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated) return;
            if (Content.XamlRoot is { } root && FocusManager.GetFocusedElement(root) is null)
                PasteZone.Focus(FocusState.Programmatic);
        };
    }

    public void ShowAndActivate()
    {
        AppWindow.Show();
        Activate();
        NativeMethods.SetForegroundWindow(_hwnd);
        PasteZone.Focus(FocusState.Programmatic);
        WindowingProbe.EmitWindowPositioned(_hwnd, "paste", "Center");
    }

    private void ApplyChrome()
    {
        Title = PasteText.Get("Paste_WindowTitle");
        SystemBackdrop = new DesktopAcrylicBackdrop();

        var presenter = OverlappedPresenter.Create();
        presenter.IsMinimizable = false;
        presenter.IsMaximizable = false;
        presenter.IsResizable = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;

        uint corners = NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(
            _hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref corners, sizeof(uint));
        uint border = NativeMethods.DWMWA_COLOR_NONE;
        NativeMethods.DwmSetWindowAttribute(
            _hwnd, NativeMethods.DWMWA_BORDER_COLOR, ref border, sizeof(uint));

        long exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        NativeMethods.SetWindowLongPtr(
            _hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle | NativeMethods.WS_EX_TOOLWINDOW));

        double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int width = Math.Min((int)Math.Round(WidthDip * scale), work.Width);
        int height = Math.Min((int)Math.Round(HeightDip * scale), work.Height);
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(
            work.X + (work.Width - width) / 2,
            work.Y + (work.Height - height) / 2,
            width,
            height));
    }

    private void ApplyLabels()
    {
        string close = PasteText.Get("Paste_Close");
        ToolTipService.SetToolTip(CloseButton, close);
        AutomationProperties.SetName(CloseButton, close);

        PasteZone.PlaceholderText = PasteText.Get("Paste_Zone_Placeholder");
        AutomationProperties.SetName(PasteZone, PasteText.Get("Paste_Zone_Name"));
        AutomationProperties.SetHelpText(PasteZone, PasteText.Get("Paste_Zone_HelpText"));
        PasteMenuItem.Text = PasteText.Get("Paste_Zone_PasteItem");
        PasteMenuItem.KeyboardAcceleratorTextOverride = PasteText.Get("Paste_Zone_PasteShortcut");

        AutomationProperties.SetName(PasteList, PasteText.Get("Paste_List_Name"));
        SavingText.Text = PasteText.Get("Paste_List_Saving");

        ChooseFolderButton.Content = PasteText.Get("Paste_Folder_Choose");
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape) return;
        e.Handled = true;
        Close();
    }
}
