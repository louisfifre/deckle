namespace Deckle.Folders;

public sealed record FolderGrouping(IReadOnlyList<AddedFolder> Ungrouped, IReadOnlyList<GroupedFolders> Groups)
{
    public static FolderGrouping Of(IReadOnlyList<AddedFolder> folders, IReadOnlyList<FolderGroup> groups)
    {
        var known = new HashSet<string>(groups.Select(g => g.Id), StringComparer.Ordinal);
        AddedFolder[] ungrouped = [.. folders.Where(f => f.GroupId is null || !known.Contains(f.GroupId))];
        GroupedFolders[] grouped =
        [
            .. groups.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).Select(g => new GroupedFolders(g, [.. folders.Where(f => f.GroupId == g.Id)])),
        ];
        return new FolderGrouping(ungrouped, grouped);
    }

    public IEnumerable<AddedFolder> InPaneOrder => Groups.SelectMany(g => g.Folders).Concat(Ungrouped);
}

public sealed record GroupedFolders(FolderGroup Group, IReadOnlyList<AddedFolder> Folders);
