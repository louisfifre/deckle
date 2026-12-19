using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private readonly Uri? _app;

    public static Action<Uri>? OpenApp { get; set; }

    public static Action<Uri>? CloseApp { get; set; }

    internal static string ProgramsFolder => ProgramsFolderForReview ?? Environment.GetFolderPath(Environment.SpecialFolder.Programs);

    public static string? ProgramsFolderForReview { get; set; }

    public static Func<BrowserWindow?>? ShowBrowser { get; set; }

    public Uri? AppAddress => _app;

    private bool KeepsSession => !_isPrivate && _app is null;

    private static string AppsDirectory => Path.Combine(AppPaths.GetModuleDirectory(ModuleKey), "Apps");

    private string AppIconPath => Path.Combine(AppsDirectory, WebApps.Key(_app!) + ".ico");

    internal static string IconPathOf(Uri address) => Path.Combine(AppsDirectory, WebApps.Key(address) + ".ico");

    private void ConfigureAsApp()
    {
        Nav.IsPaneVisible = false;
        PageCard.Margin = new Thickness(0);
        PageCard.CornerRadius = new CornerRadius(0);
        PageCard.BorderThickness = new Thickness(0);
        try
        {
            WebAppShell.SetWindowAppId(_hwnd, WebApps.AppUserModelId(_app!));
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException)
        {
            DeckleBrowserViewsSource.Log.WebAppShellFailed("window", ExceptionTypeName.Of(ex));
        }
    }

    private void ForgetAppIdentity()
    {
        try { WebAppShell.SetWindowAppId(_hwnd, null); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException)
        {
        }
    }

    private void KeepAppIcon(byte[] png)
    {
        if (WebApps.IcoFromPng(png) is not { } ico) return;
        try
        {
            Directory.CreateDirectory(AppsDirectory);
            File.WriteAllBytes(AppIconPath, ico);
            AppWindow.SetIcon(AppIconPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void OnInstallAppClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is PanelItem panel) _ = InstallAppAsync(panel);
    }

    private async Task InstallAppAsync(PanelItem panel)
    {
        using var gesture = new GestureScope(BrowserGesture.InstallApp);
        if (!WebApps.IsAppAddress(panel.Item.Url, out Uri? address) || address is null)
        {
            gesture.Outcome = "refused";
            return;
        }

        string? name = await AskAppNameAsync(panel.Title.Length > 0 ? panel.Title : SiteName.Display(address));
        if (name is null)
        {
            gesture.Outcome = "dismissed";
            return;
        }

        try
        {
            InstallApp(address, name, ProgramsFolder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or System.Runtime.InteropServices.COMException or InvalidCastException)
        {
            DeckleBrowserViewsSource.Log.WebAppShellFailed("shortcut", ExceptionTypeName.Of(ex));
            gesture.Outcome = "failed";
            return;
        }
        OpenApp?.Invoke(address);
    }

    private static string InstallApp(Uri address, string name, string programsFolder)
    {
        string? iconPath = null;
        if (FaviconPath(address.AbsoluteUri) is { } favicon && File.Exists(favicon)
            && WebApps.IcoFromPng(File.ReadAllBytes(favicon)) is { } ico)
        {
            Directory.CreateDirectory(AppsDirectory);
            iconPath = IconPathOf(address);
            File.WriteAllBytes(iconPath, ico);
        }

        Directory.CreateDirectory(programsFolder);
        string lnk = Path.Combine(programsFolder, name + ".lnk");
        WebAppShell.WriteShortcut(lnk, Environment.ProcessPath!, WebApps.ShortcutArguments(address), iconPath, WebApps.AppUserModelId(address));
        return lnk;
    }

    private async Task<string?> AskAppNameAsync(string suggested)
    {
        await _dialogGate.WaitAsync();
        try
        {
            var box = new TextBox
            {
                Header = BrowserText.Get("InstallApp_NameHeader"),
                Text = WebApps.ShortcutName(suggested),
            };
            box.SelectAll();
            var dialog = new ContentDialog
            {
                XamlRoot = Content.XamlRoot,
                Title = BrowserText.Get("InstallApp_Title"),
                Content = new StackPanel
                {
                    Spacing = 12,
                    Children =
                    {
                        new TextBlock { Text = BrowserText.Get("InstallApp_Explanation"), TextWrapping = TextWrapping.Wrap },
                        box,
                    },
                },
                PrimaryButtonText = BrowserText.Get("InstallApp_Install"),
                CloseButtonText = BrowserText.Get("InstallApp_Cancel"),
                DefaultButton = ContentDialogButton.Primary,
            };
            box.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = WebApps.ShortcutName(box.Text).Length > 0;
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return null;
            string name = WebApps.ShortcutName(box.Text);
            return name.Length > 0 ? name : null;
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public string? AppUserModelIdForReview => WebAppShell.GetWindowAppId(_hwnd);

    public static string InstallAppForReview(Uri address, string name, string programsFolder) =>
        InstallApp(address, WebApps.ShortcutName(name), programsFolder);
}
