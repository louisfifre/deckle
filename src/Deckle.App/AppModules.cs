using Deckle.Catalog;
using Deckle.Modules;

namespace Deckle.App;

internal static class AppModules
{
    public static void RegisterAll()
    {
        ModuleRegistry.Register(new ModuleDescriptor
        {
            Id = ModuleIds.Transcription,
            Glyph = Glyphs.Speech,
            Order = 100,
            DefaultSelected = true,
        });

        ModuleRegistry.Register(new ModuleDescriptor
        {
            Id = ModuleIds.Rewrite,
            Glyph = Glyphs.Sparkle,
            Order = 200,
            DefaultSelected = true,
            DependsOn = [ModuleIds.Transcription],
        });

        ModuleRegistry.Register(new ModuleDescriptor
        {
            Id = ModuleIds.Autocorrect,
            Glyph = Glyphs.Autocorrect,
            Order = 300,
            DefaultSelected = true,
        });

        ModuleRegistry.Register(new ModuleDescriptor
        {
            Id = ModuleIds.Ambient,
            Glyph = Glyphs.Lightbulb,
            Order = 400,
        });

        ModuleRegistry.Register(new ModuleDescriptor
        {
            Id = ModuleIds.Trackpad,
            Glyph = Glyphs.Trackpad,
            Order = 500,
        });

        ModuleRegistry.Register(new ModuleDescriptor
        {
            Id = ModuleIds.PrecisionScroll,
            Glyph = Glyphs.Mouse,
            Order = 550,
        });

        ModuleRegistry.Register(new ModuleDescriptor
        {
            Id = ModuleIds.Orchestration,
            Glyph = Glyphs.Games,
            Order = 560,
        });

        ModuleRegistry.Register(new ModuleDescriptor
        {
            Id = ModuleIds.Anytype,
            Glyph = Glyphs.List,
            Order = 600,
        });
    }
}
