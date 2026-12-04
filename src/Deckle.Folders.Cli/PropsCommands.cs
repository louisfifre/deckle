namespace Deckle.Folders.Cli;

// props get, set-text, add-label, remove-label, create.
internal static class PropsCommands
{
    public static object Get(CommandContext context)
    {
        string path = ItemPaths.Existing(context.Input("path"), out bool isFolder);
        ItemPropertyStore store = context.Properties();
        return new
        {
            path,
            kind = isFolder ? "folder" : "file",
            properties = Read(store, path),
        };
    }

    public static object SetText(CommandContext context)
    {
        string path = ItemPaths.Existing(context.Input("path"), out _);
        ItemPropertyStore store = context.Properties();
        ItemProperty property = PropertyLookup.FindText(store, context.Input("property"));
        if (!store.SetDescription(path, context.Input("value"), DateTimeOffset.Now))
        {
            throw new CommandFailure("Error.TextNotSet", "Reason.NoFolderAbove");
        }
        return Changed(store, path, property);
    }

    public static object AddLabel(CommandContext context)
    {
        string path = ItemPaths.Existing(context.Input("path"), out _);
        ItemPropertyStore store = context.Properties();
        ItemProperty property = PropertyLookup.FindLabels(store, context.Input("property"));
        if (store.AddLabel(path, property.Id, context.Input("label")) is null)
        {
            throw new CommandFailure("Error.LabelNotChanged", "Reason.EmptyLabel");
        }
        return Changed(store, path, property);
    }

    public static object RemoveLabel(CommandContext context)
    {
        string path = ItemPaths.Existing(context.Input("path"), out _);
        ItemPropertyStore store = context.Properties();
        ItemProperty property = PropertyLookup.FindLabels(store, context.Input("property"));
        if (!store.RemoveLabel(path, property.Id, context.Input("label")))
        {
            throw new CommandFailure("Error.LabelNotChanged", "Reason.LabelNotCarried", context.Input("label"));
        }
        return Changed(store, path, property);
    }

    public static object Create(CommandContext context)
    {
        ItemPropertyStore store = context.Properties();
        string name = context.Input("name");
        ItemProperty? created = store.Create(name, out PropertyRefusal refusal);
        if (created is null)
        {
            string reason = refusal switch
            {
                PropertyRefusal.EmptyName => "Reason.EmptyName",
                PropertyRefusal.BuiltInName => "Reason.BuiltInName",
                _ => "Reason.NameTaken",
            };
            throw new CommandFailure("Error.PropertyNotCreated", reason, name.Trim());
        }
        return new { property = PropertyLookup.Describe(created) };
    }

    // The item's value of one property after a change.
    private static object Changed(ItemPropertyStore store, string path, ItemProperty property) => new
    {
        path,
        property = PropertyLookup.Describe(property),
        value = Describe(store.Read(path).Single().Properties.Single(v => v.Property.Id == property.Id)),
    };

    private static object[] Read(ItemPropertyStore store, string path) =>
        [.. store.Read(path).SelectMany(group => group.Properties).Select(Describe)];

    // text and model for a text property, labels for the others; empty is
    // true for a property with no value.
    private static object Describe(ItemPropertyValue value) => value.Property.Kind switch
    {
        PropertyKind.Text => new
        {
            id = value.Property.Id,
            name = value.Property.Name,
            kind = "text",
            builtIn = value.Property.BuiltIn,
            empty = !value.HasValue,
            text = value.Text ?? "",
            labels = (string[])[],
            model = value.Model,
        },
        _ => new
        {
            id = value.Property.Id,
            name = value.Property.Name,
            kind = value.Property.Kind.ToString().ToLowerInvariant(),
            builtIn = value.Property.BuiltIn,
            empty = !value.HasValue,
            text = "",
            labels = value.Labels.ToArray(),
            model = "",
        },
    };
}
