namespace Deckle.Folders.Cli;

// Finds a property by the id or the name an agent gave, and states what the
// agent may do with it.
internal static class PropertyLookup
{
    public static ItemProperty Find(ItemPropertyStore store, string idOrName)
    {
        string key = idOrName.Trim();
        IReadOnlyList<ItemProperty> all = store.Properties();
        ItemProperty? found =
            all.FirstOrDefault(p => string.Equals(p.Id, key, StringComparison.OrdinalIgnoreCase))
            ?? all.FirstOrDefault(p => string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase));
        return found ?? throw new CommandFailure(
            "Error.PropertyUnknown", "Reason.PropertyUnknown", idOrName, string.Join(", ", all.Select(p => p.Id)));
    }

    public static ItemProperty FindText(ItemPropertyStore store, string idOrName)
    {
        ItemProperty property = Find(store, idOrName);
        if (property.Kind != PropertyKind.Text) throw new CommandFailure("Error.PropertyWrongKind", "Reason.NotText", idOrName);
        return property;
    }

    public static ItemProperty FindLabels(ItemPropertyStore store, string idOrName)
    {
        ItemProperty property = Find(store, idOrName);
        if (property.Kind == PropertyKind.Mark) throw new CommandFailure("Error.PropertyWrongKind", "Reason.MarkIsNotLabels");
        if (property.Kind != PropertyKind.Labels) throw new CommandFailure("Error.PropertyWrongKind", "Reason.NotLabels", idOrName);
        return property;
    }

    public static object Describe(ItemProperty property) => new
    {
        id = property.Id,
        name = property.Name,
        kind = property.Kind.ToString().ToLowerInvariant(),
        builtIn = property.BuiltIn,
    };
}
