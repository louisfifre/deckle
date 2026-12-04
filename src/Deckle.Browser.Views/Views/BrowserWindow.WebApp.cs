using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

// ─── Browser window: a site installed as an app ─────────────────────────────
//
// « Install as app », on a tab or a pinned site, asks for the app's name and
// writes a Start menu entry that runs DeckleBrowser.exe --app <address>; the
// app opens at once. An app's window is this window in its app mode: the
// site's page alone, without the panel, under Windows' own title bar with the
// page's title and the site's icon, and its own button in the taskbar. It
// shares the browser's engine, profile and security layer: the same sign-ins,
// the same permissions, the same ad blocker. Its page is never suspended, its
// session and history are not kept, and a window its page asks for opens as a
// tab of the browser.
public sealed partial class BrowserWindow
{
    // The site of an app's window; null for the browser's own window.
    private readonly Uri? _app;

    /// <summary>Opens an app's window on an address; set by the application,
    /// which owns its windows.</summary>
    public static Action<Uri>? OpenApp { get; set; }

    public static Action<Uri>? CloseApp { get; set; }

    internal static string ProgramsFolder => ProgramsFolderForReview ?? Environment.GetFolderPath(Environment.SpecialFolder.Programs);

    public static string? ProgramsFolderForReview { get; set; }

    /// <summary>Shows the browser's window and returns it; set by the
    /// application. An app's window opens there what its page asks to open.</summary>
    public static Func<BrowserWindow?>? ShowBrowser { get; set; }

    /// <summary>The site this window is the app of, null for the browser.</summary>
    public Uri? AppAddress => _app;

    // The session and the history are kept by the browser's own window alone.
    private bool KeepsSession => !_isPrivate && _app is null;

    private static string AppsDirectory => Path.Combine(AppPaths.GetModuleDirectory(ModuleKey), "Apps");

    private string AppIconPath => Path.Combine(AppsDirectory, WebApps.Key(_app!) + ".ico");

    internal static string IconPathOf(Uri address) => Path.Combine(AppsDirectory, WebApps.Key(address) + ".ico");

    // No panel and a page from edge to edge; the taskbar gives the window the
    // app's button.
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
            // The window still works; it shares Deckle Browser's taskbar button.
            DeckleBrowserViewsSource.Log.WebAppShellFailed("window", ex.GetType().Name);
        }
    }

    private void ForgetAppIdentity()
    {
        try { WebAppShell.SetWindowAppId(_hwnd, null); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException)
        {
            // The window is going anyway.
        }
    }

    // The site's icon, kept as the app's: the window shows it now, the Start
    // menu entry reads it from the file.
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
            // The icon is only a convenience.
        }
    }

    // ── Installing ───────────────────────────────────────────────────────────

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
            DeckleBrowserViewsSource.Log.WebAppShellFailed("shortcut", ex.GetType().Name);
            gesture.Outcome = "failed";
            return;
        }
        OpenApp?.Invoke(address);
    }

    // The icon the site left in the cache becomes the app's, then the Start
    // menu entry is written; an entry of the same name is replaced. Returns
    // the entry's file.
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

    // The app's name, the Start menu entry's: the page's title to start with.
    // Null when the person cancels or leaves no usable name.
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

    // ── What the self-check uses ─────────────────────────────────────────────

    /// <summary>The identity the taskbar reads on this window; null when it
    /// has none, as the browser's own window.</summary>
    public string? AppUserModelIdForReview => WebAppShell.GetWindowAppId(_hwnd);

    /// <summary>Writes an app's Start menu entry as the menu does, without the
    /// question, in <paramref name="programsFolder"/>: a walk never writes the
    /// real Start menu.</summary>
    public static string InstallAppForReview(Uri address, string name, string programsFolder) =>
        InstallApp(address, WebApps.ShortcutName(name), programsFolder);
}
