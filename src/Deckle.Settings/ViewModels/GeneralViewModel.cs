using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Catalog;
using Deckle.Shell;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Localization;

namespace Deckle.Settings;

public partial class GeneralViewModel : ObservableObject
{
    private bool _isSyncing;

    [ObservableProperty]
    public partial string Theme { get; set; }

    partial void OnThemeChanged(string value)
    {
        if (_isSyncing) return;
        PushToSettings();
        SettingsHost.ApplyTheme?.Invoke(value);
    }

    [ObservableProperty]
    public partial string Animations { get; set; }

    partial void OnAnimationsChanged(string value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    [ObservableProperty]
    public partial HotkeyChord? RecordHotkey { get; set; }

    [ObservableProperty]
    public partial HotkeyChord? AmbientLightHotkey { get; set; }

    [ObservableProperty]
    public partial HotkeyChord? AutocorrectHotkey { get; set; }

    [ObservableProperty]
    public partial HotkeyChord? TaskbarCoverHotkey { get; set; }

    [ObservableProperty]
    public partial HotkeyChord? PrecisionScrollHotkey { get; set; }

    [ObservableProperty]
    public partial HotkeyChord? RewriteHotkey { get; set; }

    [ObservableProperty]
    public partial HotkeyChord? TrackpadHotkey { get; set; }

    partial void OnRecordHotkeyChanged(HotkeyChord? value) => OnHotkeyChanged("Hotkeys.Record", value);
    partial void OnAmbientLightHotkeyChanged(HotkeyChord? value) => OnHotkeyChanged("Hotkeys.AmbientLight", value);
    partial void OnAutocorrectHotkeyChanged(HotkeyChord? value) => OnHotkeyChanged("Hotkeys.Autocorrect", value);
    partial void OnTaskbarCoverHotkeyChanged(HotkeyChord? value) => OnHotkeyChanged("Hotkeys.TaskbarCover", value);
    partial void OnPrecisionScrollHotkeyChanged(HotkeyChord? value) => OnHotkeyChanged("Hotkeys.PrecisionScroll", value);
    partial void OnRewriteHotkeyChanged(HotkeyChord? value) => OnHotkeyChanged("Hotkeys.Rewrite", value);
    partial void OnTrackpadHotkeyChanged(HotkeyChord? value) => OnHotkeyChanged("Hotkeys.Trackpad", value);

    private void OnHotkeyChanged(string name, HotkeyChord? value)
    {
        if (_isSyncing) return;
        PushHotkeysToSettings();
    }

    [ObservableProperty]
    public partial bool AutostartEnabled { get; set; }

    partial void OnAutostartEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        bool ok = value ? StartupService.StartStartup() : StartupService.StopStartup();

        _isSyncing = true;
        try
        {
            if (ok)
            {
                if (!value) ElevatedStartupEnabled = false;
            }
            else
            {
                AutostartEnabled = !value;
            }
        }
        finally { _isSyncing = false; }
    }

    [ObservableProperty]
    public partial bool ElevatedStartupEnabled { get; set; }

    partial void OnElevatedStartupEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        var issue = ElevatedStartupIssue.None;
        bool ok = value ? ElevatedStartupService.TryEnable(out issue) : ElevatedStartupService.Disable();

        _isSyncing = true;
        try
        {
            if (ok)
            {
                AutostartEnabled = true;
                ElevatedStartupIssue = ElevatedStartupIssue.None;
            }
            else
            {
                ElevatedStartupEnabled = !value;
                ElevatedStartupIssue = issue;
            }
        }
        finally { _isSyncing = false; }
    }

    [ObservableProperty]
    public partial ElevatedStartupIssue ElevatedStartupIssue { get; set; }

    public string DataFolder => AppPaths.UserDataRoot;

    public event EventHandler<string>? DataFolderMoveRequested;

    private void RequestDataFolderMove(string target)
    {
        OnPropertyChanged(nameof(DataFolder));
        DataFolderMoveRequested?.Invoke(this, target);
    }

    [ObservableProperty]
    public partial bool DataFolderMoveInFlight { get; set; }

    [ObservableProperty]
    public partial bool UpdateAutoCheckEnabled { get; set; }

    partial void OnUpdateAutoCheckEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    [ObservableProperty]
    public partial bool DeveloperMode { get; set; }

    partial void OnDeveloperModeChanged(bool value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    [ObservableProperty]
    public partial string BackupDirectory { get; set; }

    public ObservableCollection<BackupInfo> Backups { get; } = new();

    public BackupInfo? LatestBackup => Backups.Count > 0 ? Backups[0] : null;

    public bool HasBackup => LatestBackup is not null;

    public string LatestBackupSummary => LatestBackup is null
        ? Loc.GetFrom("Deckle.Settings", "GeneralBackupInfo_None")
        : string.Format(
            System.Globalization.CultureInfo.CurrentCulture,
            Loc.GetFrom("Deckle.Settings", "GeneralBackupInfo_Summary_Format"),
            Path.GetFileName(LatestBackup.Path),
            LatestBackup.DisplayName);

    partial void OnBackupDirectoryChanged(string value)
    {
        if (_isSyncing) return;
        PushToSettings();
        RefreshBackups();
    }

    public void RefreshBackups()
    {
        Backups.Clear();
        foreach (var b in SettingsBackupService.ListBackups())
            Backups.Add(b);

        OnPropertyChanged(nameof(LatestBackup));
        OnPropertyChanged(nameof(HasBackup));
        OnPropertyChanged(nameof(LatestBackupSummary));
    }

    public GeneralViewModel()
    {
        _isSyncing = true;

        var appearance = new AppearanceSettings();
        var paths = new PathsSettings();
        var updates = new UpdatesSettings();

        Theme = appearance.Theme;
        Animations = appearance.Animations;
        AutostartEnabled = StartupService.DefaultEnabled;
        ElevatedStartupEnabled = ElevatedStartupService.DefaultEnabled;
        BackupDirectory = paths.BackupDirectory;
        UpdateAutoCheckEnabled = updates.AutoCheckEnabled;
        DeveloperMode = new DeveloperSettings().DeveloperMode;
        LoadHotkeys(new HotkeysSettings());
    }

    public void Load()
    {
        _isSyncing = true;
        try
        {
            var shell = SettingsService.Instance.Current;
            Theme = shell.Appearance.Theme;
            Animations = shell.Appearance.Animations;
            bool elevated = ElevatedStartupService.Probe(out var elevatedIssue);
            ElevatedStartupEnabled = elevated;
            ElevatedStartupIssue = elevatedIssue;
            AutostartEnabled = elevated || AutostartService.IsEnabled();
            BackupDirectory = shell.Paths.BackupDirectory;
            UpdateAutoCheckEnabled = shell.Updates.AutoCheckEnabled;
            DeveloperMode = shell.Developer.DeveloperMode;
            LoadHotkeys(shell.Hotkeys);
        }
        finally
        {
            _isSyncing = false;
        }

        RefreshBackups();
    }

    public void LoadHotkeys()
    {
        _isSyncing = true;
        try { LoadHotkeys(SettingsService.Instance.Current.Hotkeys); }
        finally { _isSyncing = false; }
    }

    private void PushToSettings()
    {
        var shell = SettingsService.Instance.Current;
        shell.Appearance.Theme = Theme;
        shell.Appearance.Animations = Animations;
        shell.Paths.BackupDirectory = BackupDirectory ?? "";
        shell.Updates.AutoCheckEnabled = UpdateAutoCheckEnabled;
        shell.Developer.DeveloperMode = DeveloperMode;
        SettingsService.Instance.Save();
    }

    private void PushHotkeysToSettings()
    {
        var shell = SettingsService.Instance.Current;
        shell.Hotkeys.Record = RecordHotkey;
        shell.Hotkeys.AmbientLight = AmbientLightHotkey;
        shell.Hotkeys.Autocorrect = AutocorrectHotkey;
        shell.Hotkeys.TaskbarCover = TaskbarCoverHotkey;
        shell.Hotkeys.PrecisionScroll = PrecisionScrollHotkey;
        shell.Hotkeys.Rewrite = RewriteHotkey;
        shell.Hotkeys.Trackpad = TrackpadHotkey;
        SettingsService.Instance.Save();
    }

    private void LoadHotkeys(HotkeysSettings hotkeys)
    {
        RecordHotkey = hotkeys.Record;
        AmbientLightHotkey = hotkeys.AmbientLight;
        AutocorrectHotkey = hotkeys.Autocorrect;
        TaskbarCoverHotkey = hotkeys.TaskbarCover;
        PrecisionScrollHotkey = hotkeys.PrecisionScroll;
        RewriteHotkey = hotkeys.Rewrite;
        TrackpadHotkey = hotkeys.Trackpad;
    }
}
