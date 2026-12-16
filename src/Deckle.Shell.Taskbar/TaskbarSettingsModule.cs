using Deckle.Catalog;

namespace Deckle.Shell.Taskbar;

public static class TaskbarSettingsModule
{
    public const string ModuleId = "taskbar";

    public const string ResourceLibrary = "Deckle.Shell.Taskbar";

    public const string PageTag = "Deckle.Shell.Taskbar.TaskbarPage, Deckle.Shell.Taskbar";

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = ModuleId,
        PageTag = PageTag,
        OwningAssembly = ResourceLibrary,
        Glyph = Glyphs.Taskbar,
        Order = order,
    };
}
