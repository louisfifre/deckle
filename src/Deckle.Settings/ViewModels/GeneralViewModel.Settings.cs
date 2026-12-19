using System;
using System.Collections.Generic;
using System.Linq;
using Deckle.Catalog;
using Deckle.Core;
using Deckle.Shell;
using Deckle.Localization;

namespace Deckle.Settings;

public partial class GeneralViewModel
{
    public IReadOnlyList<SettingDescriptor> AppearanceSettings =>
    [
        Setting.Choice<string>("GeneralAppThemeCard",
            () => Theme,
            value => Theme = value,
            [
                ("System", "GeneralThemeSystem"),
                ("Light", "GeneralThemeLight"),
                ("Dark", "GeneralThemeDark"),
            ],
            defaultValue: () => new AppearanceSettings().Theme),
        Setting.Choice<string>("GeneralAnimationsCard",
            () => Animations,
            value => Animations = value,
            [
                ("System", "GeneralAnimationsSystem"),
                ("On", "GeneralAnimationsOn"),
                ("Reduced", "GeneralAnimationsReduced"),
            ],
            defaultValue: () => new AppearanceSettings().Animations),
    ];

    public static readonly IReadOnlyList<string> DictationHotkeyIds = ["record", "rewrite"];
    public static readonly IReadOnlyList<string> InputHotkeyIds = ["precision-scroll", "trackpad", "autocorrect"];
    public static readonly IReadOnlyList<string> DisplayHotkeyIds = ["taskbar-cover", "ambient"];

    public IReadOnlyList<SettingDescriptor> DictationHotkeys =>
    [
        Hotkey("record", "GeneralHotkeyRecordCard", () => RecordHotkey, v => RecordHotkey = v,
            () => new HotkeysSettings().Record, allowUnbound: false),
        Hotkey("rewrite", "GeneralHotkeyRewriteCard", () => RewriteHotkey, v => RewriteHotkey = v,
            () => new HotkeysSettings().Rewrite),
    ];

    public IReadOnlyList<SettingDescriptor> InputHotkeys =>
    [
        Hotkey("precision-scroll", "GeneralHotkeyPrecisionScrollCard", () => PrecisionScrollHotkey, v => PrecisionScrollHotkey = v,
            () => new HotkeysSettings().PrecisionScroll),
        Hotkey("trackpad", "GeneralHotkeyTrackpadCard", () => TrackpadHotkey, v => TrackpadHotkey = v,
            () => new HotkeysSettings().Trackpad),
        Hotkey("autocorrect", "GeneralHotkeyAutocorrectCard", () => AutocorrectHotkey, v => AutocorrectHotkey = v,
            () => new HotkeysSettings().Autocorrect),
    ];

    public IReadOnlyList<SettingDescriptor> DisplayHotkeys =>
    [
        Hotkey("taskbar-cover", "GeneralHotkeyTaskbarCoverCard", () => TaskbarCoverHotkey, v => TaskbarCoverHotkey = v,
            () => new HotkeysSettings().TaskbarCover),
        Hotkey("ambient", "GeneralHotkeyAmbientLightCard", () => AmbientLightHotkey, v => AmbientLightHotkey = v,
            () => new HotkeysSettings().AmbientLight),
    ];

    public static bool AnyHotkeyAvailable(IReadOnlyList<string> ids)
        => ids.Any(IsHotkeyActionAvailable);

    private (string Id, string LabelKey, Func<HotkeyChord?> Get)[] HotkeyEntries =>
    [
        ("record", "GeneralHotkeyRecordCard", () => RecordHotkey),
        ("rewrite", "GeneralHotkeyRewriteCard", () => RewriteHotkey),
        ("precision-scroll", "GeneralHotkeyPrecisionScrollCard", () => PrecisionScrollHotkey),
        ("trackpad", "GeneralHotkeyTrackpadCard", () => TrackpadHotkey),
        ("autocorrect", "GeneralHotkeyAutocorrectCard", () => AutocorrectHotkey),
        ("taskbar-cover", "GeneralHotkeyTaskbarCoverCard", () => TaskbarCoverHotkey),
        ("ambient", "GeneralHotkeyAmbientLightCard", () => AmbientLightHotkey),
    ];

    private SettingDescriptor Hotkey(
        string id, string labelKey, Func<HotkeyChord?> get, Action<HotkeyChord?> set,
        Func<HotkeyChord?> defaultValue, bool allowUnbound = true)
        => Setting.Hotkey(labelKey, get, set,
            new HotkeyArgs(allowUnbound),
            visibleWhen: () => IsHotkeyActionAvailable(id),
            defaultValue: defaultValue,
            advisory: () => DuplicateHotkeyAdvisory(id, get()));

    private static bool IsHotkeyActionAvailable(string id)
        => SettingsHost.IsHotkeyActionAvailable?.Invoke(id) ?? true;

    private string? DuplicateHotkeyAdvisory(string id, HotkeyChord? chord)
    {
        if (chord is not { IsComplete: true } c) return null;

        foreach (var other in HotkeyEntries)
        {
            if (other.Id == id || !IsHotkeyActionAvailable(other.Id)) continue;
            if (other.Get() == c)
            {
                string header = Loc.GetFrom("Deckle.Settings", $"{other.LabelKey}/Header");
                return string.Format(Loc.GetFrom("Deckle.Settings", "GeneralHotkeyAlreadyUsed_Format"), header);
            }
        }
        foreach (ProfileHotkey profile in SettingsHost.ProfileHotkeys?.Invoke() ?? [])
        {
            if (profile.Chord == c)
                return string.Format(
                    Loc.GetFrom("Deckle.Settings", "GeneralHotkeyAlreadyUsed_Format"),
                    ProfileHotkeyHeader(profile.ProfileName));
        }
        return null;
    }

    public static string ProfileHotkeyHeader(string profileName)
        => string.Format(Loc.GetFrom("Deckle.Settings", "HotkeysPage_ProfileHotkey_Format"), profileName);

    public IReadOnlyList<SettingDescriptor> StartupSettings =>
    [
        Setting.Toggle("GeneralAutostartCard",
            () => AutostartEnabled,
            value => AutostartEnabled = value,
            defaultValue: () => StartupService.DefaultEnabled),
        Setting.Toggle("GeneralStartElevatedCard",
            () => ElevatedStartupEnabled,
            value => ElevatedStartupEnabled = value,
            defaultValue: () => ElevatedStartupService.DefaultEnabled),
    ];

    public IReadOnlyList<SettingDescriptor> UpdatesSettings =>
    [
        Setting.Toggle("GeneralUpdateAutoCheckCard",
            () => UpdateAutoCheckEnabled,
            value => UpdateAutoCheckEnabled = value,
            defaultValue: () => new UpdatesSettings().AutoCheckEnabled),
    ];

    public IReadOnlyList<SettingDescriptor> DeveloperSettings =>
    [
        Setting.Toggle("GeneralDeveloperModeCard",
            () => DeveloperMode,
            value => DeveloperMode = value,
            defaultValue: () => new DeveloperSettings().DeveloperMode),
    ];

    public IReadOnlyList<SettingDescriptor> ApplicationDataSettings =>
    [
        Setting.Path("GeneralBackupLocationCard",
            () => BackupDirectory,
            value => BackupDirectory = value,
            new PathArgs(
                FolderPickerMode.Configure,
                DefaultPath: () => AppPaths.SettingsBackupDirectory),
            defaultValue: () => new PathsSettings().BackupDirectory),
    ];

    public IReadOnlyList<SettingDescriptor> DataFolderSettings =>
    [
        Setting.Path("GeneralDataFolderCard",
            () => DataFolder,
            RequestDataFolderMove,
            new PathArgs(
                SettingsHost.RelocateDataRoot is null
                    ? FolderPickerMode.OpenOnly
                    : FolderPickerMode.Configure,
                DefaultPath: () => AppPaths.UserDataRoot),
            enabledWhen: () => !DataFolderMoveInFlight,
            defaultValue: SettingsHost.RelocateDataRoot is null
                ? null
                : () => AppPaths.DefaultUserDataRoot),
    ];
}
