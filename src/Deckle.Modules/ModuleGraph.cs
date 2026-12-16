namespace Deckle.Modules;

public static class ModuleGraph
{
    public static IReadOnlySet<string> WithDependencies(
        IReadOnlyList<ModuleDescriptor> catalog, IEnumerable<string> selection, string id)
    {
        var result = new HashSet<string>(selection, StringComparer.Ordinal);
        var byId = catalog.ToDictionary(m => m.Id, StringComparer.Ordinal);

        var pending = new Stack<string>();
        pending.Push(id);
        while (pending.Count > 0)
        {
            string current = pending.Pop();
            if (!byId.ContainsKey(current) || !result.Add(current)) continue;
            foreach (string dep in byId[current].DependsOn)
                pending.Push(dep);
        }

        return result;
    }

    public static IReadOnlySet<string> WithoutDependents(
        IReadOnlyList<ModuleDescriptor> catalog, IEnumerable<string> selection, string id)
    {
        var result = new HashSet<string>(selection, StringComparer.Ordinal);

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>();
        pending.Push(id);
        while (pending.Count > 0)
        {
            string current = pending.Pop();
            if (!visited.Add(current)) continue;
            result.Remove(current);
            foreach (ModuleDescriptor m in catalog)
            {
                if (m.DependsOn.Contains(current, StringComparer.Ordinal))
                    pending.Push(m.Id);
            }
        }

        return result;
    }

    public static bool DependenciesMet(
        IReadOnlyList<ModuleDescriptor> catalog, IReadOnlySet<string> selection, string id)
    {
        ModuleDescriptor? module = catalog.FirstOrDefault(m => m.Id == id);
        return module is null
            || module.DependsOn.All(dep => selection.Contains(dep) || !catalog.Any(m => m.Id == dep));
    }

    public static IReadOnlySet<string> WithoutUnmetDependencies(
        IReadOnlyList<ModuleDescriptor> catalog, IEnumerable<string> selection)
    {
        IReadOnlySet<string> result = new HashSet<string>(selection, StringComparer.Ordinal);
        foreach (ModuleDescriptor m in catalog)
        {
            if (!result.Contains(m.Id)) result = WithoutDependents(catalog, result, m.Id);
        }

        return result;
    }
}
