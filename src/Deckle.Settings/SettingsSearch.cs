using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Settings;

public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "GeneralAppThemeCard",
            Keywords = ["appearance", "dark mode", "color"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralAnimationsCard",
            Keywords = ["motion", "reduce motion", "accessibility", "effects", "outline", "hud"],
        },

        new SettingSearchEntry
        {
            LabelKey = "GeneralAutostartCard",
            Keywords = ["boot", "startup", "autostart", "login"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralStartElevatedCard",
            Keywords = ["admin", "administrator", "uac", "privileges"],
        },

        new SettingSearchEntry
        {
            LabelKey = "GeneralUpdateAutoCheckCard",
            Keywords = ["update", "upgrade", "automatic", "check", "release"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralVersionCard",
            Keywords = ["version", "install", "new release", "upgrade"],
        },

        new SettingSearchEntry
        {
            LabelKey = "GeneralBackupExpander",
            Keywords = ["export", "import", "save"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralBackupLocationCard",
            Keywords = ["backup", "folder", "path", "cloud"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralBackupInfoCard",
            Keywords = ["snapshot", "restore"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralDataFolderCard",
            Keywords = ["directory", "path", "storage", "move"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralRerunSetupCard",
            Keywords = ["onboarding", "reconfigure", "reinstall"],
        },

        new SettingSearchEntry
        {
            LabelKey = "GeneralDeveloperModeCard",
            Keywords = ["developer", "advanced", "preview", "alpha",
                "screenshot", "capture", "review", "debug"],
        },
    ];

    public static IReadOnlyList<SettingSearchEntry> HotkeyEntries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "GeneralHotkeyRecordCard",
            Keywords = ["shortcut", "hotkey", "keybinding", "dictation", "transcription"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralHotkeyRewriteCard",
            Keywords = ["shortcut", "hotkey", "keybinding", "rewrite"],
        },

        new SettingSearchEntry
        {
            LabelKey = "GeneralHotkeyPrecisionScrollCard",
            Keywords = ["shortcut", "hotkey", "keybinding", "precision scrolling"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralHotkeyTrackpadCard",
            Keywords = ["shortcut", "hotkey", "keybinding", "trackpad"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralHotkeyAutocorrectCard",
            Keywords = ["shortcut", "hotkey", "keybinding", "autocorrect"],
        },

        new SettingSearchEntry
        {
            LabelKey = "GeneralHotkeyTaskbarCoverCard",
            Keywords = ["shortcut", "hotkey", "keybinding", "taskbar fade", "taskbar cover"],
        },
        new SettingSearchEntry
        {
            LabelKey = "GeneralHotkeyAmbientLightCard",
            Keywords = ["shortcut", "hotkey", "keybinding", "ambient light"],
        },
    ];
}
