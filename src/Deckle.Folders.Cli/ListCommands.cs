using System.Globalization;

namespace Deckle.Folders.Cli;

// list --folder <folder> [--properties a,b]: the items of a folder, folders
// first then files in the order of the file tool (FolderListing), each with the
// properties the screen can show for it: type, size, date (modified), mark,
// tags, description and the properties of the person's own. The name is always
// there. Without --properties every property the screen offers is given.
internal static class ListCommands
{
    public static object Run(CommandContext context)
    {
        string folder = ItemPaths.ExistingFolder(context.Input("folder"));
        ItemPropertyStore store = context.Properties();
        string[] ids = Chosen(store, context.Optional("properties"));

        FolderListingResult listing = FolderListing.List(folder);
        if (!listing.Succeeded) throw new CommandFailure("Error.NotListed", "Reason.FolderNotListed", folder);

        var items = new List<object>(listing.Entries.Count);
        foreach (FolderEntry entry in listing.Entries)
        {
            var values = new Dictionary<string, object?>(StringComparer.Ordinal);
            Dictionary<string, ItemPropertyValue>? stored = ids.Any(IsStored)
                ? store.Read(entry.Path).SelectMany(g => g.Properties).ToDictionary(v => v.Property.Id, StringComparer.Ordinal)
                : null;
            foreach (string id in ids) values[id] = ValueOf(id, entry, stored);
            items.Add(new
            {
                name = entry.Name,
                path = entry.Path,
                kind = entry.IsFolder ? "folder" : "file",
                properties = values,
            });
        }
        return new { folder, count = items.Count, properties = ids, items };
    }

    private static bool IsStored(string id) => id is not (ViewPropertyId.Modified or ViewPropertyId.Type or ViewPropertyId.Size);

    // The ids asked for, once each, the screen's offered ones when none were.
    private static string[] Chosen(ItemPropertyStore store, string? asked)
    {
        if (asked is null) return [.. ViewProperties.Offered(store)];

        var ids = new List<string>();
        foreach (string word in asked.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string id = word.ToLowerInvariant() switch
            {
                "name" => "",
                "date" or ViewPropertyId.Modified => ViewPropertyId.Modified,
                ViewPropertyId.Type => ViewPropertyId.Type,
                ViewPropertyId.Size => ViewPropertyId.Size,
                _ => PropertyLookup.Find(store, word).Id,
            };
            if (id.Length > 0 && !ids.Contains(id, StringComparer.Ordinal)) ids.Add(id);
        }
        return [.. ids];
    }

    private static object? ValueOf(string id, FolderEntry entry, Dictionary<string, ItemPropertyValue>? stored)
    {
        switch (id)
        {
            case ViewPropertyId.Modified:
                return entry.Modified.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            case ViewPropertyId.Type:
                return entry.IsFolder ? "folder" : Path.GetExtension(entry.Name).TrimStart('.').ToLowerInvariant();
            case ViewPropertyId.Size:
                return entry.Size;
        }
        if (stored is null || !stored.TryGetValue(id, out ItemPropertyValue? value)) return id == ItemProperty.MarkId ? "" : null;
        return value.Property.Kind switch
        {
            PropertyKind.Text => value.Text ?? "",
            PropertyKind.Mark => value.Labels.FirstOrDefault()?.ToLowerInvariant() ?? "",
            _ => value.Labels.ToArray(),
        };
    }
}
