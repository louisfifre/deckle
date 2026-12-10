using Deckle.Catalog;

namespace Deckle.Shell.Taskbar;

public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_BackgroundCard",
            Keywords = ["taskbar", "background", "transparent", "translucent", "acrylic", "fill"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_BarThicknessCard",
            Keywords = ["taskbar", "thickness", "width", "height", "thin", "narrow", "size", "vertical", "work area", "maximized"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_CompactTaskButtonsCard",
            Keywords = ["taskbar", "buttons", "apps", "icons", "spacing", "compact", "vertical", "start", "task view", "button height", "size"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_CompactClockCard",
            Keywords = ["taskbar", "clock", "time", "date", "stacked", "lines", "compact"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_LargerThumbnailsCard",
            Keywords = ["taskbar", "thumbnails", "previews", "hover", "size", "larger", "bigger", "width", "height"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_ShowAllTrayIconsCard",
            Keywords = ["taskbar", "tray", "notification area", "overflow", "icons", "show all"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_CompactTrayCard",
            Keywords = ["taskbar", "tray", "notification area", "icons", "spacing", "icon spacing", "compact", "vertical", "quick settings"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_StartMenuFullHeightCard",
            Keywords = ["start", "start menu", "height", "tall", "full height", "size"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_StartMenuWidthCard",
            Keywords = ["start", "start menu", "width", "wide", "narrow", "fill", "size", "portrait", "vertical screen"],
        },
        new SettingSearchEntry
        {
            LabelKey = "TaskbarPage_WindowsKeyShowsTaskbarCard",
            Keywords = ["windows key", "win key", "start", "start menu", "taskbar", "focus", "game", "fullscreen", "shortcut"],
        },
    ];

    // The Windows apps page's cards, registered with that page (WindowsAppsSettingsModule).
    public static IReadOnlyList<SettingSearchEntry> WindowsAppsEntries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "WindowsAppsPage_BackgroundCard",
            Keywords = ["windows", "apps", "settings", "background", "acrylic", "mica", "blur", "transparent", "translucent", "material", "backdrop"],
        },
        new SettingSearchEntry
        {
            LabelKey = "WindowsAppsPage_InactiveBlurCard",
            Keywords = ["windows", "apps", "background", "acrylic", "blur", "inactive", "focus", "unfocused", "flat"],
        },
    ];
}
