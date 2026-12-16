namespace Deckle.FolderMap;

public sealed record MapSection(MapItemKind Kind, IReadOnlyList<MapItem> Items)
{
    public int Count => Items.Count;
}
