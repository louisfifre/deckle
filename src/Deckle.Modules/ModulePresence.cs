using Deckle.Core;

namespace Deckle.Modules;

public static class ModulePresence
{
    private static readonly object _gate = new();
    private static PresenceChoice? _choice;
    private static bool _loaded;

    public static string FilePath => FilePathUnder(AppPaths.UserDataRoot);

    public static string FilePathUnder(string dataRoot) =>
        Path.Combine(dataRoot, "modules", "presence.json");

    public static bool IsPresent(string id)
    {
        PresenceChoice? choice = Load();
        return choice is null || choice.Includes(id);
    }

    public static IReadOnlySet<string>? Choice =>
        Load()?.Resolve(Catalogue());

    public static IReadOnlySet<string> DefaultChoice() =>
        DefaultChoiceFor(ModuleRegistry.Modules);

    public static IReadOnlySet<string> DefaultChoiceFor(IReadOnlyList<ModuleDescriptor> catalogue)
    {
        IReadOnlySet<string> seed = new HashSet<string>(StringComparer.Ordinal);
        foreach (ModuleDescriptor module in catalogue.Where(m => m.DefaultSelected))
            seed = ModuleGraph.WithDependencies(catalogue, seed, module.Id);
        return seed;
    }

    public static void Save(IReadOnlyCollection<string> present)
    {
        IReadOnlyCollection<string> known = Catalogue();
        PresenceFile.SaveTo(FilePath, present, known);
        lock (_gate)
        {
            _choice = new PresenceChoice(
                new HashSet<string>(present, StringComparer.Ordinal),
                new HashSet<string>(known, StringComparer.Ordinal));
            _loaded = true;
        }
        DeckleModulesSource.Log.PresenceSaved();
        DeckleModulesSource.Log.PresenceSavedDetail(
            string.Join(",", present), string.Join(",", known));
    }

    public static void SaveUnder(string dataRoot, IReadOnlyCollection<string> present) =>
        PresenceFile.SaveTo(FilePathUnder(dataRoot), present, Catalogue());

    private static IReadOnlyCollection<string> Catalogue() =>
        [.. ModuleRegistry.Modules.Select(m => m.Id)];

    private static PresenceChoice? Load()
    {
        lock (_gate)
        {
            if (_loaded) return _choice;
            _choice = PresenceFile.LoadFrom(FilePath);
            _loaded = true;
            DeckleModulesSource.Log.PresenceLoaded();
            DeckleModulesSource.Log.PresenceLoadedDetail(
                _choice is null ? "default-all" : "file",
                _choice is null ? "" : string.Join(",", _choice.Present),
                _choice is null ? "" : string.Join(",", _choice.Known));
            return _choice;
        }
    }
}
