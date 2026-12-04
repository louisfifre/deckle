using Deckle.FolderMap;

namespace Deckle.Folders.Cli;

// map --folder <folder>: what the Map tool finds in the folder, without a
// model: each file an agent reads or runs with its kind, its length, what it
// weighs for a model (an estimate), when an agent reads it ("read": always,
// whenNeeded or never, as the Map's Read property), the date it was changed,
// and the links between the files, with the totals the Map shows. Ctrl+C stops
// the reading: what was found is printed with "stopped": true and no link.
internal static class MapCommands
{
    public static object Run(CommandContext context)
    {
        string folder = ItemPaths.ExistingFolder(context.Input("folder"));
        MapInventory map = MapInventory.Read(folder, progress: null, context.Cancel);
        if (!map.Succeeded) throw new CommandFailure("Error.NotMapped", "Reason.FolderNotListed", folder);

        return new
        {
            folder = map.Folder,
            stopped = map.IsStopped,
            truncated = map.IsTruncated,
            empty = map.IsEmpty,
            alwaysReadTokens = map.EstimatedAlwaysReadTokens,
            startupTokens = map.EstimatedStartupTokens,
            items = map.Items.Select(item => new
            {
                id = item.Id,
                name = item.Name,
                kind = Camel(item.Kind.ToString()),
                kindName = Wording.Get($"Map.Kind.{item.Kind}"),
                path = item.Path,
                relativePath = item.RelativePath,
                line = item.DeclaredAtLine,
                lines = item.Lines,
                bytes = item.Size,
                tokens = item.EstimatedTokens,
                startupTokens = item.EstimatedStartupTokens,
                read = Camel(item.Loading switch { MapLoading.AtSessionStart => "Always", MapLoading.OnDemand => "WhenNeeded", _ => "Never" }),
                readName = Wording.Get($"Map.Read.{item.Loading}"),
                modified = item.Modified.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
                summary = item.Summary,
                links = map.Neighbours(item).Count,
            }).ToArray(),
            links = map.Links.Select(link => new
            {
                from = link.FromId,
                to = link.ToId,
                bothWays = map.IsMutual(link),
            }).ToArray(),
            skipped = map.Skipped.Select(s => new { path = s.RelativePath, reason = Camel(s.Reason.ToString()) }).ToArray(),
        };
    }

    private static string Camel(string word) => char.ToLowerInvariant(word[0]) + word[1..];
}
