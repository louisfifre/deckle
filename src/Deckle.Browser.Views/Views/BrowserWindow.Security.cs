using System.Collections.ObjectModel;
using System.Diagnostics;
using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Web.WebView2.Core;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private readonly HttpsFirst _https = new();
    private readonly SitePermissions _permissions;
    private readonly List<DownloadEntry> _downloads = [];
    private readonly List<(string Host, string Folder)> _hostMappings = [];

    private readonly SemaphoreSlim _dialogGate = new(1, 1);
    private ContentDialog? _permissionDialog;
    private PermissionDecision? _permissionOverride;
    private bool _engineChecked;
    private bool _environmentLost;
    private CoreWebView2Environment? _watchedEnvironment;

    private static string PermissionsPath => Path.Combine(AppPaths.GetModuleDirectory("browser"), "permissions.json");

    private sealed class DownloadEntry(string fileName, string filePath)
    {
        public string FileName { get; } = fileName;
        public string FilePath { get; } = filePath;
        public CoreWebView2DownloadState State { get; set; } = CoreWebView2DownloadState.InProgress;
    }

    private void SecurityWire(PanelItem panel, CoreWebView2 core)
    {
        StrictTrackingApplied = WebViewSettings.Apply(core, _settings.StrictTracking) && _settings.StrictTracking;
        foreach ((string host, string folder) in _hostMappings)
            core.SetVirtualHostNameToFolderMapping(host, folder, CoreWebView2HostResourceAccessKind.Allow);

        core.NavigationStarting += (_, args) => OnNavigationStarting(panel, core, args);
        core.PermissionRequested += (_, args) => OnPermissionRequested(args);
        core.DownloadStarting += (_, args) => OnDownloadStarting(args);
        core.LaunchingExternalUriScheme += (_, args) => OnLaunchingExternalUriScheme(args);
        core.ProcessFailed += (_, args) => OnProcessFailed(panel, args);
    }

    public bool StrictTrackingApplied { get; private set; }

    private void OpenPrivateWindow()
    {
        using var gesture = new GestureScope(BrowserGesture.PrivateWindow);
        new BrowserWindow(true).ShowAndActivate();
    }

    public bool IsPrivate => _isPrivate;

    public bool? WebViewIsPrivate => ShownCore?.Profile.IsInPrivateModeEnabled;

    private void OnNavigationStarting(PanelItem panel, CoreWebView2 core, CoreWebView2NavigationStartingEventArgs args)
    {
        if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out Uri? uri)) return;

        if (_https.Upgrade(uri) is { } secure)
        {
            args.Cancel = true;
            panel.UpgradedFrom = uri;
            string target = secure.AbsoluteUri;
            DispatcherQueue.TryEnqueue(() =>
            {
                if (panel.View?.CoreWebView2 is { } live) live.Navigate(target);
            });
            return;
        }

        NavigationBegan(panel, args.IsRedirected);
        AdblockNavigationStarting(panel, core, uri, args.IsRedirected);

        bool sameSite = panel.UpgradedFrom is { } from
            && uri.Scheme == Uri.UriSchemeHttps
            && string.Equals(uri.IdnHost, from.IdnHost, StringComparison.OrdinalIgnoreCase);
        if (!sameSite)
        {
            panel.UpgradedFrom = null;
            if (panel.Notice != PageNotice.None)
            {
                panel.Notice = PageNotice.None;
                if (_shown == panel) UpdateNotice();
            }
        }
    }

    private static bool IsConnectionFailure(CoreWebView2WebErrorStatus status) => status is
        CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect
        or CoreWebView2WebErrorStatus.CertificateExpired
        or CoreWebView2WebErrorStatus.ClientCertificateContainsErrors
        or CoreWebView2WebErrorStatus.CertificateRevoked
        or CoreWebView2WebErrorStatus.CertificateIsInvalid
        or CoreWebView2WebErrorStatus.ServerUnreachable
        or CoreWebView2WebErrorStatus.Timeout
        or CoreWebView2WebErrorStatus.ConnectionAborted
        or CoreWebView2WebErrorStatus.ConnectionReset
        or CoreWebView2WebErrorStatus.Disconnected
        or CoreWebView2WebErrorStatus.CannotConnect
        or CoreWebView2WebErrorStatus.HostNameNotResolved;

    private static void NavigationBegan(PanelItem panel, bool redirected)
    {
        if (redirected && panel.NavigationWorkId is not null) return;
        EndNavigation(panel, "superseded", "None");
        panel.NavigationWorkId = WorkId.Next();
        panel.NavigationStartedAt = Stopwatch.GetTimestamp();
        BrowserActivity.NavigationBegan();
        DeckleBrowserViewsSource.Log.NavigationStarted(panel.NavigationWorkId);
    }

    private static void EndNavigation(PanelItem panel, string outcome, string webError)
    {
        if (panel.NavigationWorkId is not { } workId) return;
        panel.NavigationWorkId = null;
        DeckleBrowserViewsSource.Log.NavigationEnded(
            outcome, webError, (long)Stopwatch.GetElapsedTime(panel.NavigationStartedAt).TotalMilliseconds, workId);
    }

    private void OnNavigationCompleted(PanelItem panel, CoreWebView2NavigationCompletedEventArgs args)
    {
        EndNavigation(panel, args.IsSuccess ? "done" : "failed", args.IsSuccess ? "None" : args.WebErrorStatus.ToString());
        _completedNavigations++;
        if (args.IsSuccess)
        {
            panel.UpgradedFrom = null;
            if (panel.Notice != PageNotice.None)
            {
                panel.Notice = PageNotice.None;
                if (_shown == panel) UpdateNotice();
            }
            return;
        }

        if (panel.UpgradedFrom is not null && IsConnectionFailure(args.WebErrorStatus))
        {
            panel.Notice = PageNotice.NoSecureConnection;
            if (_shown == panel) UpdateNotice();
        }
    }

    private void UpdateNotice()
    {
        switch (_shown?.Notice ?? PageNotice.None)
        {
            case PageNotice.NoSecureConnection:
                NoticeBar.Message = BrowserText.Get("Notice_NoHttps");
                PageNoticeButton.Content = BrowserText.Get("Notice_ContinueAnyway");
                NoticeBar.IsOpen = true;
                break;
            case PageNotice.Crashed:
                NoticeBar.Message = BrowserText.Get("Notice_Crashed");
                PageNoticeButton.Content = BrowserText.Get("Notice_Reload");
                NoticeBar.IsOpen = true;
                break;
            default:
                NoticeBar.IsOpen = false;
                break;
        }
    }

    private void OnPageNoticeAction(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.PageNotice);
        if (_shown is not { } panel) return;
        switch (panel.Notice)
        {
            case PageNotice.NoSecureConnection when panel.UpgradedFrom is { } from:
                _https.AllowHttp(from.IdnHost);
                panel.Notice = PageNotice.None;
                UpdateNotice();
                panel.UpgradedFrom = null;
                ShownCore?.Navigate(from.AbsoluteUri);
                break;
            case PageNotice.Crashed:
                ReloadAfterCrash(panel);
                break;
        }
    }

    private void OnProcessFailed(PanelItem panel, CoreWebView2ProcessFailedEventArgs args)
    {
        DeckleBrowserViewsSource.Log.ProcessFailed(args.ProcessFailedKind.ToString());
        switch (args.ProcessFailedKind)
        {
            case CoreWebView2ProcessFailedKind.RenderProcessExited:
            case CoreWebView2ProcessFailedKind.RenderProcessUnresponsive:
                panel.Notice = PageNotice.Crashed;
                break;
            case CoreWebView2ProcessFailedKind.BrowserProcessExited:
                _environmentLost = true;
                foreach (PanelItem each in AllItems.Where(p => p.View is not null && p.Generation == _environmentGeneration))
                    each.Notice = PageNotice.Crashed;
                break;
            default:
                return;
        }
        if (_shown is not null) UpdateNotice();
    }

    private void ReloadAfterCrash(PanelItem panel)
    {
        panel.Notice = PageNotice.None;
        if (!_environmentLost)
        {
            UpdateNotice();
            panel.View?.CoreWebView2?.Reload();
            return;
        }

        _environmentLost = false;
        _environmentTask = null;
        _environmentGeneration++;
        DetachEnvironment();
        _environment = null;
        foreach (PanelItem each in AllItems.Where(p => p.View is not null && p.Generation < _environmentGeneration).ToList())
        {
            each.Notice = PageNotice.None;
            each.Started = false;
            DisposeView(each);
        }
        _engineChecked = false;
        ApplySelection();
    }

    private void OnEnvironmentReady(CoreWebView2Environment environment)
    {
        if (_engineChecked) return;
        _engineChecked = true;

        string version = environment.BrowserVersionString;
        DeckleBrowserViewsSource.Log.EngineVersion(version);
        EngineVersion = version;
        if (WebEngine.IsOutOfDate(version)) ShowEngineBar("Engine_OutOfDate");

        DetachEnvironment();
        _watchedEnvironment = environment;
        environment.NewBrowserVersionAvailable += OnNewBrowserVersionAvailable;
    }

    private void DetachEnvironment()
    {
        if (_watchedEnvironment is null) return;
        _watchedEnvironment.NewBrowserVersionAvailable -= OnNewBrowserVersionAvailable;
        _watchedEnvironment = null;
    }

    private void OnNewBrowserVersionAvailable(CoreWebView2Environment sender, object args) =>
        DispatcherQueue.TryEnqueue(() => ShowEngineBar("Engine_Newer"));

    private void OnEngineBarClosed(InfoBar sender, InfoBarClosedEventArgs args) => sender.Visibility = Visibility.Collapsed;

    private void ShowSessionBar()
    {
        DeckleBrowserViewsSource.Log.SessionFileSetAside();
        SessionBar.Message = BrowserText.Get("SessionDamaged_Message");
        SessionBar.Visibility = Visibility.Visible;
        SessionBar.IsOpen = true;
    }

    private void ShowEngineBar(string key)
    {
        EngineBar.Message = BrowserText.Get(key);
        EngineBar.Visibility = Visibility.Visible;
        EngineBar.IsOpen = true;
    }

    public string EngineVersion { get; private set; } = "";

    private static PermissionKind KindOf(CoreWebView2PermissionKind kind) => kind switch
    {
        CoreWebView2PermissionKind.Camera => PermissionKind.Camera,
        CoreWebView2PermissionKind.Microphone => PermissionKind.Microphone,
        CoreWebView2PermissionKind.Geolocation => PermissionKind.Geolocation,
        CoreWebView2PermissionKind.Notifications => PermissionKind.Notifications,
        CoreWebView2PermissionKind.ClipboardRead => PermissionKind.ClipboardRead,
        _ => PermissionKind.Other,
    };

    private static string OriginOf(Uri uri) => uri.GetLeftPart(UriPartial.Authority);

    private void OnPermissionRequested(CoreWebView2PermissionRequestedEventArgs args)
    {
        args.SavesInProfile = false;
        if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out Uri? uri))
        {
            args.State = CoreWebView2PermissionState.Deny;
            return;
        }

        PermissionKind kind = KindOf(args.PermissionKind);
        string origin = OriginOf(uri);
        if (_permissions.Get(origin, kind) is { } stored)
        {
            args.State = StateOf(stored);
            return;
        }

        Windows.Foundation.Deferral deferral = args.GetDeferral();
        _ = AnswerPermissionAsync(args, origin, kind, uri.IdnHost, deferral);
    }

    private static CoreWebView2PermissionState StateOf(PermissionDecision decision) =>
        decision == PermissionDecision.Allow ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;

    private async Task AnswerPermissionAsync(
        CoreWebView2PermissionRequestedEventArgs args, string origin, PermissionKind kind, string host, Windows.Foundation.Deferral deferral)
    {
        try
        {
            args.State = StateOf(await AskPermissionAsync(origin, kind, host));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            args.State = CoreWebView2PermissionState.Deny;
        }
        finally
        {
            deferral.Complete();
        }
    }

    private async Task<PermissionDecision> AskPermissionAsync(string origin, PermissionKind kind, string host)
    {
        await _dialogGate.WaitAsync();
        try
        {
            if (_permissions.Get(origin, kind) is { } already) return already;

            var dialog = new ContentDialog
            {
                XamlRoot = Content.XamlRoot,
                Title = BrowserText.Get("Permission_Title"),
                Content = string.Format(BrowserText.Get("Permission_Question"),
                    RegistrableDomain.Of(host), BrowserText.Get("Permission_Do_" + kind)),
                PrimaryButtonText = BrowserText.Get("Permission_Allow"),
                SecondaryButtonText = BrowserText.Get("Permission_Block"),
                DefaultButton = ContentDialogButton.Secondary,
            };
            _permissionOverride = null;
            _permissionDialog = dialog;
            ContentDialogResult result = await dialog.ShowAsync();
            _permissionDialog = null;

            PermissionDecision? answer = _permissionOverride ?? result switch
            {
                ContentDialogResult.Primary => PermissionDecision.Allow,
                ContentDialogResult.Secondary => PermissionDecision.Block,
                _ => null,
            };
            _permissionOverride = null;
            using var gesture = new GestureScope(BrowserGesture.PermissionAnswer);
            if (answer is not { } decision)
            {
                gesture.Outcome = "dismissed";
                return PermissionDecision.Block;
            }

            _permissions.Set(origin, kind, decision);
            SavePermissions();
            return decision;
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    private void SavePermissions()
    {
        if (_isPrivate) return;
        try { _permissions.Save(PermissionsPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleBrowserViewsSource.Log.SessionSaveFailed(ExceptionTypeName.Of(ex));
        }
    }

    private void OnSiteSettingsOpening(object sender, object e)
    {
        using var gesture = new GestureScope(BrowserGesture.SiteSettingsOpen);
        FillSiteSettings();
    }

    private void FillSiteSettings()
    {
        SiteSettingsPanel.Children.Clear();
        IReadOnlyList<StoredPermission> stored = _current is { } uri && SiteName.Display(uri).Length > 0
            ? _permissions.ForOrigin(OriginOf(uri))
            : [];

        SiteSettingsPanel.Children.Add(new TextBlock
        {
            Text = SiteName.Display(_current),
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
        });
        if (_shown is { PageUrl.Length: > 0 } shown)
        {
            var connection = new TextBlock
            {
                Text = BrowserText.Get(SiteName.IsNotSecure(new Uri(shown.PageUrl)) ? "SiteSettings_NotSecure" : "SiteSettings_Secure"),
                TextWrapping = TextWrapping.Wrap,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(connection, "SiteConnection");
            SiteSettingsPanel.Children.Add(connection);
            var blocker = new ToggleSwitch
            {
                Header = BrowserText.Get("SiteSettings_Blocker"),
                IsOn = !BlockerOff.IsOff(shown.PageUrl),
            };
            blocker.Toggled += OnSiteBlockerToggled;
            SiteSettingsPanel.Children.Add(blocker);
        }
        if (stored.Count == 0)
        {
            SiteSettingsPanel.Children.Add(new TextBlock
            {
                Text = BrowserText.Get("SiteSettings_Empty"),
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                TextWrapping = TextWrapping.Wrap,
            });
            return;
        }

        foreach (StoredPermission permission in stored)
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock
            {
                Text = $"{string.Format(BrowserText.Get("Permission_Name_" + permission.Kind), permission.Scheme)}: "
                    + BrowserText.Get(permission.Decision == PermissionDecision.Allow ? "Permission_Allowed" : "Permission_Blocked"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            var remove = new Button { Content = BrowserText.Get("Permission_Remove"), Tag = permission };
            remove.Click += OnRemovePermissionClick;
            Grid.SetColumn(remove, 1);
            row.Children.Add(remove);
            SiteSettingsPanel.Children.Add(row);
        }
    }

    private void OnRemovePermissionClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is not StoredPermission permission) return;
        RemovePermission(permission);
        FillSiteSettings();
    }

    private void RemovePermission(StoredPermission permission)
    {
        _permissions.Remove(permission.Origin, permission.Kind, permission.Scheme);
        SavePermissions();
    }

    private void OnDownloadStarting(CoreWebView2DownloadStartingEventArgs args)
    {
        args.Handled = true;
        Windows.Foundation.Deferral deferral = args.GetDeferral();
        _ = DecideDownloadAsync(args, deferral);
    }

    private async Task DecideDownloadAsync(CoreWebView2DownloadStartingEventArgs args, Windows.Foundation.Deferral deferral)
    {
        try
        {
            string suggested = Path.GetFileName(args.ResultFilePath);

            if (DownloadSafety.IsExecutable(suggested) && !await ConfirmAsync(
                    BrowserText.Get("Download_ExecutableTitle"), BrowserText.Get("Download_ExecutableBody"),
                    BrowserText.Get("Download_Confirm"), BrowserText.Get("Download_Cancel")))
            {
                args.Cancel = true;
                return;
            }

            string extension = Path.GetExtension(suggested);
            var picker = new FileSavePicker
            {
                SuggestedFileName = Path.GetFileNameWithoutExtension(suggested),
                SuggestedStartLocation = PickerLocationId.Downloads,
            };
            if (extension.Length > 0) picker.FileTypeChoices.Add(extension.TrimStart('.').ToUpperInvariant(), [extension]);
            else picker.FileTypeChoices.Add(BrowserText.Get("Download_AllFiles"), ["."]);
            InitializeWithWindow.Initialize(picker, _hwnd);

            StorageFile? file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                args.Cancel = true;
                return;
            }

            args.ResultFilePath = file.Path;
            var entry = new DownloadEntry(file.Name, file.Path);
            _downloads.Insert(0, entry);
            CoreWebView2DownloadOperation operation = args.DownloadOperation;
            operation.StateChanged += (_, _) => entry.State = operation.State;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException
                                       or UnauthorizedAccessException)
        {
            args.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    private void OnDownloadsOpening(object sender, object e)
    {
        using var gesture = new GestureScope(BrowserGesture.DownloadsOpen);
        DownloadsPanel.Children.Clear();
        if (_downloads.Count == 0)
        {
            DownloadsPanel.Children.Add(new TextBlock
            {
                Text = BrowserText.Get("Downloads_Empty"),
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            });
            return;
        }

        foreach (DownloadEntry entry in _downloads)
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = entry.FileName, TextTrimming = TextTrimming.CharacterEllipsis });
            text.Children.Add(new TextBlock
            {
                Text = BrowserText.Get(entry.State switch
                {
                    CoreWebView2DownloadState.Completed => "Download_Completed",
                    CoreWebView2DownloadState.Interrupted => "Download_Failed",
                    _ => "Download_InProgress",
                }),
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            });
            row.Children.Add(text);
            var open = new Button { Content = BrowserText.Get("Download_OpenFolder"), Tag = entry };
            open.Click += OnOpenDownloadFolderClick;
            Grid.SetColumn(open, 1);
            row.Children.Add(open);
            DownloadsPanel.Children.Add(row);
        }
    }

    private void OnOpenDownloadFolderClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is not DownloadEntry entry) return;
        var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
        start.ArgumentList.Add($"/select,{entry.FilePath}");
        try { Process.Start(start)?.Dispose(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    private int _externalCancelled;
    private int _externalRaised;
    private int _externalAsked;
    private int _externalLaunched;
    private ContentDialog? _externalDialog;

    private void OnLaunchingExternalUriScheme(CoreWebView2LaunchingExternalUriSchemeEventArgs args)
    {
        args.Cancel = true;
        _externalRaised++;
        if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out Uri? uri)
            || !Uri.TryCreate(args.InitiatingOrigin, UriKind.Absolute, out Uri? from))
        {
            _externalCancelled++;
            return;
        }
        string origin = OriginOf(from);
        bool alwaysAllowed = _permissions.Get(origin, PermissionKind.ExternalApp, uri.Scheme) == PermissionDecision.Allow;
        ExternalLaunchAnswer answer = ExternalLaunchRule.Decide(args.IsUserInitiated, alwaysAllowed);
        if (answer == ExternalLaunchAnswer.Cancel)
        {
            _externalCancelled++;
            return;
        }
        _ = LaunchExternalAsync(uri, origin, from.IdnHost, answer == ExternalLaunchAnswer.Ask);
    }

    private async Task LaunchExternalAsync(Uri uri, string origin, string host, bool ask)
    {
        try
        {
            bool allowed = !ask || await AskExternalAsync(uri, origin, host);
            if (allowed)
            {
                _externalLaunched++;
                await Launcher.LaunchUriAsync(uri);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
        }
    }

    private async Task<bool> AskExternalAsync(Uri uri, string origin, string host)
    {
        IReadOnlyList<Windows.ApplicationModel.AppInfo> handlers = await Launcher.FindUriSchemeHandlersAsync(uri.Scheme);
        string name = handlers.Count > 0 && handlers[0].DisplayInfo.DisplayName is { Length: > 0 } display ? display : uri.Scheme;

        await _dialogGate.WaitAsync();
        try
        {
            if (_permissions.Get(origin, PermissionKind.ExternalApp, uri.Scheme) == PermissionDecision.Allow) return true;

            var always = new CheckBox { Content = BrowserText.Get("External_Always") };
            var dialog = new ContentDialog
            {
                XamlRoot = Content.XamlRoot,
                Title = string.Format(BrowserText.Get("External_Title"), name, RegistrableDomain.Of(host)),
                Content = always,
                PrimaryButtonText = BrowserText.Get("External_Open"),
                CloseButtonText = BrowserText.Get("External_Cancel"),
                DefaultButton = ContentDialogButton.Close,
            };
            _externalAsked++;
            _externalDialog = dialog;
            ContentDialogResult result;
            try { result = await dialog.ShowAsync(); }
            finally { _externalDialog = null; }
            bool open = result == ContentDialogResult.Primary;
            using var gesture = new GestureScope(BrowserGesture.ExternalAppAnswer);
            if (!open)
            {
                gesture.Outcome = "cancelled";
                return false;
            }
            if (always.IsChecked == true)
            {
                _permissions.Set(origin, PermissionKind.ExternalApp, PermissionDecision.Allow, uri.Scheme);
                SavePermissions();
            }
            return true;
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    private async Task<bool> ConfirmAsync(string? title, string body, string yes, string no)
    {
        await _dialogGate.WaitAsync();
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = Content.XamlRoot,
                Title = title,
                Content = body,
                PrimaryButtonText = yes,
                CloseButtonText = no,
                DefaultButton = ContentDialogButton.Close,
            };
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public void MapVirtualHost(string host, string folder)
    {
        _hostMappings.Add((host, folder));
        foreach (PanelItem panel in AllItems)
            panel.View?.CoreWebView2?.SetVirtualHostNameToFolderMapping(host, folder, CoreWebView2HostResourceAccessKind.Allow);
    }

    public async Task<bool> WaitForPermissionQuestionAsync(TimeSpan timeout)
    {
        var clock = Stopwatch.StartNew();
        while (_permissionDialog is null || !_permissionDialog.IsLoaded)
        {
            if (clock.Elapsed > timeout) return false;
            await Task.Delay(50);
        }
        return true;
    }

    public void AnswerPermission(PermissionDecision decision)
    {
        _permissionOverride = decision;
        _permissionDialog?.Hide();
    }

    public PermissionDecision? StoredPermissionOf(string origin, PermissionKind kind) => _permissions.Get(origin, kind);

    public void ShowDownloads() => DownloadsFlyout.ShowAt(DownloadsButton);

    public void HideDownloads() => DownloadsFlyout.Hide();

    public int DownloadCount => _downloads.Count;

    public int ExternalLaunchesCancelledForReview => _externalCancelled;

    public int ExternalLaunchesRaisedForReview => _externalRaised;

    public int ExternalQuestionsAskedForReview => _externalAsked;

    public int ExternalLaunchesOpenedForReview => _externalLaunched;

    public bool ExternalQuestionOnScreenForReview => _externalDialog is { IsLoaded: true };

    public bool CancelExternalQuestionForReview()
    {
        if (_externalDialog is not { IsLoaded: true } dialog) return false;
        Button? button = FindAll<Button>(dialog).FirstOrDefault(b => b.Name == "CloseButton");
        return button is not null && InvokeByAutomation(button);
    }
}
