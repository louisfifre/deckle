using System;
using System.IO;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Catalog;
using Deckle.Settings;
using Deckle.Core;
using Deckle.Shell;
using Deckle.Diagnostics;
using Deckle.Localization;

namespace Deckle.Settings;

public sealed partial class GeneralPage : Page
{
    public GeneralViewModel ViewModel { get; } = new();

    public GeneralPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        ComposeAppearanceSection();
        ComposeStartupSection();
        ComposeUpdatesSection();
        ComposeApplicationDataSection();
        ComposeDataFolderSection();
        ComposeDeveloperSection();

        foreach (var composer in new[]
                 { _appearanceComposer, _startupComposer, _updatesComposer,
                   _applicationDataComposer, _dataFolderComposer, _developerComposer })
            composer!.DirtyChanged += (_, _) => GateResetAll();

        ViewModel.DataFolderMoveRequested += OnDataFolderMoveRequested;
        WireToastsElevatedInfoBar();
        WireElevatedStartupInfoBar();
        WireInterfaceCapture();

        LoadAndSync();
    }

    private SettingsComposer? _appearanceComposer;

    private void ComposeAppearanceSection()
    {
        _appearanceComposer = new SettingsComposer(TopHost, ViewModel);
        _appearanceComposer.Compose(ViewModel.AppearanceSettings);
    }

    private SettingsComposer? _startupComposer;

    private void ComposeStartupSection()
    {
        _startupComposer = new SettingsComposer(TopHost, ViewModel);
        _startupComposer.Compose(ViewModel.StartupSettings);
    }

    private SettingsComposer? _updatesComposer;

    private void ComposeUpdatesSection()
    {
        _updatesComposer = new SettingsComposer(UpdatesHost, ViewModel);
        _updatesComposer.DirtyChanged += (_, _) =>
            UpdatesSection.IsResetEnabled = _updatesComposer.IsDirty();
        _updatesComposer.Compose(ViewModel.UpdatesSettings);
    }

    private SettingsComposer? _developerComposer;

    private void ComposeDeveloperSection()
    {
        _developerComposer = new SettingsComposer(DeveloperHost, ViewModel);
        _developerComposer.DirtyChanged += (_, _) =>
            DeveloperSection.IsResetEnabled = _developerComposer.IsDirty();
        _developerComposer.Compose(ViewModel.DeveloperSettings);
    }

    private SettingsComposer? _applicationDataComposer;

    private void ComposeApplicationDataSection()
    {
        var host = new StackPanel();
        _applicationDataComposer = new SettingsComposer(host, ViewModel);
        _applicationDataComposer.DirtyChanged += (_, _) => GateApplicationDataSection();
        _applicationDataComposer.Compose(ViewModel.ApplicationDataSettings, inFold: true);

        for (int i = host.Children.Count - 1; i >= 0; i--)
        {
            UIElement card = host.Children[i];
            host.Children.RemoveAt(i);
            BackupExpander.Items.Insert(0, card);
        }
    }

    private SettingsComposer? _dataFolderComposer;

    private void ComposeDataFolderSection()
    {
        _dataFolderComposer = new SettingsComposer(DataFolderHost, ViewModel);
        _dataFolderComposer.DirtyChanged += (_, _) => GateApplicationDataSection();
        _dataFolderComposer.Compose(ViewModel.DataFolderSettings);
    }

    private void GateApplicationDataSection()
    {
        ApplicationDataSection.IsResetEnabled =
            (_applicationDataComposer?.IsDirty() ?? false) ||
            (_dataFolderComposer?.IsDirty() ?? false);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadAndSync();
    }

    private void LoadAndSync()
    {
        ViewModel.Load();
        RefreshVersionCard();
        GateResetAll();
    }

    private void RefreshVersionCard()
    {
        VersionCard.Description = SettingsHost.GetAppVersion?.Invoke() ?? "";

        string? available = SettingsHost.GetAvailableUpdateVersion?.Invoke();
        bool hasUpdate = available is not null && SettingsHost.StartUpdate is not null;
        UpdateAvailableText.Text = hasUpdate
            ? Loc.Format("GeneralUpdateAvailableLabel_Format", available!)
            : "";
        UpdateAvailableText.Visibility = hasUpdate ? Visibility.Visible : Visibility.Collapsed;
        InstallUpdateButton.Visibility = hasUpdate ? Visibility.Visible : Visibility.Collapsed;
    }

    private void InstallUpdateButton_Click(object sender, RoutedEventArgs e)
    {
        SettingsHost.StartUpdate?.Invoke();
    }

    private void GateResetAll()
    {
        Header.IsResetAllEnabled =
            (_appearanceComposer?.IsDirty() ?? false) ||
            (_startupComposer?.IsDirty() ?? false) ||
            (_updatesComposer?.IsDirty() ?? false) ||
            (_applicationDataComposer?.IsDirty() ?? false) ||
            (_dataFolderComposer?.IsDirty() ?? false) ||
            (_developerComposer?.IsDirty() ?? false);
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        _appearanceComposer?.ResetAll();
        _startupComposer?.ResetAll();
        _updatesComposer?.ResetAll();
        _developerComposer?.ResetAll();
        _applicationDataComposer?.ResetAll();
        _dataFolderComposer?.ResetAll();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("General (all)");
    }

    private void ResetUpdates_Click(object sender, RoutedEventArgs e)
    {
        _updatesComposer?.ResetAll();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Updates");
    }

    private void ResetDeveloper_Click(object sender, RoutedEventArgs e)
    {
        _developerComposer?.ResetAll();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Developer");
    }

    private void ResetApplicationData_Click(object sender, RoutedEventArgs e)
    {
        _applicationDataComposer?.ResetAll();
        _dataFolderComposer?.ResetAll();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("ApplicationData");
    }

    private async void OnDataFolderMoveRequested(object? sender, string picked)
    {
        if (SettingsHost.RelocateDataRoot is null) return;

        ViewModel.DataFolderMoveInFlight = true;
        try
        {
            await BeginDataMoveAsync(picked);
        }
        catch (Exception ex)
        {
            DeckleSettingsUxSource.Log.FolderActionFailed("relocate", ExceptionTypeName.Of(ex), ex.HResult, ex.Message);
        }
        finally
        {
            ViewModel.DataFolderMoveInFlight = false;
        }
    }

    private async Task BeginDataMoveAsync(string picked)
    {
        DataMoveInfoBar.IsOpen = false;

        string current = System.IO.Path.GetFullPath(AppPaths.UserDataRoot);
        string target  = System.IO.Path.GetFullPath(picked);

        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any()
            && !PathsEqual(target, current)
            && !PathsEqual(target, AppPaths.DefaultUserDataRoot))
            target = System.IO.Path.Combine(target, "Deckle");

        if (PathsEqual(target, current))
        {
            ShowMoveOutcome(InfoBarSeverity.Informational, Loc.Get("Settings_MoveDataSameTarget"));
            return;
        }
        if (IsNested(target, current) || IsNested(current, target)
            || (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any()))
        {
            ShowMoveOutcome(InfoBarSeverity.Error, Loc.Get("Settings_MoveDataInvalidTarget"));
            return;
        }

        long required = await Task.Run(() =>
        {
            long total = 0;
            int skipped = 0;
            Exception? lastSkip = null;
            foreach (string file in Directory.EnumerateFiles(current, "*", System.IO.SearchOption.AllDirectories))
            {
                try { total += new FileInfo(file).Length; }
                catch (Exception ex) { skipped++; lastSkip = ex; }
            }
            if (lastSkip is not null)
                DeckleSettingsSource.Log.DataSizeFilesSkippedDetail(
                    skipped, ExceptionTypeName.Of(lastSkip), lastSkip.Message);
            return total;
        });
        var drive = new DriveInfo(System.IO.Path.GetPathRoot(target)!);
        if (drive.AvailableFreeSpace < required)
        {
            ShowMoveOutcome(InfoBarSeverity.Error, Loc.Format(
                "Settings_MoveDataInsufficientSpace_Format",
                drive.Name, FormatBytes(required), FormatBytes(drive.AvailableFreeSpace)));
            return;
        }

        bool confirmed = await ConfirmationService.RequestAsync(
            this.XamlRoot,
            new ConfirmationRequest(
                Loc.Get("Settings_MoveDataDialog_Title"),
                Loc.Format("Settings_MoveDataDialog_Content_Format", FormatBytes(required), target),
                Loc.Get("Settings_MoveDataDialog_PrimaryButton"),
                IsDestructive: true));
        if (!confirmed) return;

        SettingsHost.RelocateDataRoot!.Invoke(target);
    }

    private void ShowMoveOutcome(InfoBarSeverity severity, string message)
    {
        DataMoveInfoBar.Severity = severity;
        DataMoveInfoBar.Message = message;
        DataMoveInfoBar.IsOpen = true;
    }

    private static bool PathsEqual(string a, string b) =>
        string.Equals(
            System.IO.Path.GetFullPath(a).TrimEnd('\\'),
            System.IO.Path.GetFullPath(b).TrimEnd('\\'),
            StringComparison.OrdinalIgnoreCase);

    private static bool IsNested(string child, string parent) =>
        System.IO.Path.GetFullPath(child).TrimEnd('\\')
            .StartsWith(System.IO.Path.GetFullPath(parent).TrimEnd('\\') + "\\",
                StringComparison.OrdinalIgnoreCase);

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024)               return $"{bytes} B";
        if (bytes < 1024L * 1024)       return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / 1024.0 / 1024.0:F0} MB";
        return $"{bytes / 1024.0 / 1024.0 / 1024.0:F2} GB";
    }

    private void ReRunSetupButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (SettingsHost.OpenSetupWizard is null)
            {
                DeckleSettingsSource.Log.SetupWizardHookNotWired();
                return;
            }
            SettingsHost.OpenSetupWizard.Invoke();
            DeckleSettingsSource.Log.SetupWindowOpenedFromSettings();
        }
        catch (Exception ex)
        {
            DeckleSettingsSource.Log.SetupWindowOpenFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private void CreateBackupButton_Click(object sender, RoutedEventArgs e)
    {
        SettingsBackupService.CreateBackup();
        ViewModel.RefreshBackups();
    }

    private async void RestoreBackupButton_Click(object sender, RoutedEventArgs e)
    {
        var latest = ViewModel.LatestBackup;
        if (latest is null)
        {
            DeckleSettingsSource.Log.RestoreSkippedSnapshotMissing();
            DeckleSettingsSource.Log.RestoreSkippedSnapshotMissingDetail("(no_backup)");
            return;
        }

        bool confirmed = await ConfirmationService.RequestAsync(
            this.XamlRoot,
            new ConfirmationRequest(
                Loc.Get("Settings_RestoreDialog_Title"),
                Loc.Format("Settings_RestoreDialog_Content_Format", latest.DisplayName),
                Loc.Get("Settings_RestoreDialog_PrimaryButton"),
                IsDestructive: true));
        if (!confirmed)
        {
            DeckleSettingsSource.Log.RestoreDeclined();
            return;
        }

        bool ok = SettingsBackupService.RestoreFromBackup(latest.Path);
        if (!ok) return;

        ViewModel.Load();

        SettingsHost.ApplyTheme?.Invoke(ViewModel.Theme);
    }
}
