using Deckle.Catalog;

namespace Deckle.Shell.Taskbar;

// The nav identity of the Windows apps page: a node of its own in the rail, not
// a page under Taskbar, because a person looks for the background of the
// Settings app under the apps of Windows and not under the taskbar.
//
// It lives in this module because this module owns the native engine that
// does the work: the same DLL, sent into an app's process instead of explorer.
// Its values are kept with the taskbar's (TaskbarSettings).
public static class WindowsAppsSettingsModule
{
    public const string ModuleId = "windows-apps";

    public const string PageTag = "Deckle.Shell.Taskbar.WindowsAppsPage, Deckle.Shell.Taskbar";

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = ModuleId,
        PageTag = PageTag,
        OwningAssembly = TaskbarSettingsModule.ResourceLibrary,
        LabelKey = "SettingsModuleNavLabel_WindowsApps",
        Glyph = Glyphs.Window,
        Order = order,
    };
}
