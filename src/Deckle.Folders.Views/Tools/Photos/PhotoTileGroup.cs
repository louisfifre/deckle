namespace Deckle.Folders.Views;

internal sealed class PhotoTileGroup(string header, IEnumerable<PhotoTile> tiles) : List<PhotoTile>(tiles)
{
    public string Title { get; } = header;
}
