namespace Deckle.Modules;

public static class ModuleRegistry
{
    private static readonly object _gate = new();
    private static readonly List<ModuleDescriptor> _modules = [];

    public static IReadOnlyList<ModuleDescriptor> Modules
    {
        get { lock (_gate) return _modules.OrderBy(m => m.Order).ToList(); }
    }

    public static void Register(ModuleDescriptor descriptor)
    {
        lock (_gate)
        {
            int existing = _modules.FindIndex(m => m.Id == descriptor.Id);
            if (existing >= 0) _modules[existing] = descriptor;
            else _modules.Add(descriptor);
        }
        DeckleModulesSource.Log.ModuleRegistered(
            descriptor.Id, descriptor.Order, string.Join(",", descriptor.DependsOn));
    }

    public static ModuleDescriptor? Find(string id)
    {
        lock (_gate) return _modules.Find(m => m.Id == id);
    }
}
