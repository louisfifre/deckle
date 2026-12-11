using System;
using System.Collections.Generic;
using System.Linq;
using Deckle.Catalog;

namespace Deckle.Settings;

public static class SettingsModuleRegistry
{
    private static readonly object _gate = new();
    private static readonly List<SettingsModuleDescriptor> _modules = new();

    public static IReadOnlyList<SettingsModuleDescriptor> Modules
    {
        get { lock (_gate) return _modules.OrderBy(m => m.Tier).ThenBy(m => m.Order).ToList(); }
    }

    public static event Action? Changed;

    public static void Register(SettingsModuleDescriptor descriptor)
    {
        lock (_gate)
        {
            int existing = _modules.FindIndex(m => m.Id == descriptor.Id);
            if (existing >= 0) _modules[existing] = descriptor;
            else _modules.Add(descriptor);
        }
        DeckleSettingsSource.Log.SettingsModuleRegistered(descriptor.Id, descriptor.PageTag);
        Changed?.Invoke();
    }

    public static void Unregister(string id)
    {
        bool removed;
        lock (_gate) removed = _modules.RemoveAll(m => m.Id == id) > 0;
        if (!removed) return;
        DeckleSettingsSource.Log.SettingsModuleUnregistered(id);
        Changed?.Invoke();
    }
}
