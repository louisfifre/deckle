using Deckle.Catalog;

namespace Deckle.Orchestration;

public static class OrchestrationSettingsModule
{
    public const string ResourceLibrary = "Deckle.Orchestration";

    public const string PageTag = "Deckle.Orchestration.OrchestrationPage, Deckle.Orchestration";

    private const string ModuleId = "orchestration";

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = ModuleId,
        PageTag = PageTag,
        OwningAssembly = ResourceLibrary,
        Glyph = Glyphs.Games,
        Order = order,
    };
}
