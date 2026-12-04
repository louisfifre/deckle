
namespace Deckle.Folders.Views;

// One section of the grouped gallery: its tiles, and the header the gallery
// draws above them, the section's name and its count (as the file tool's).
internal sealed class PhotoTileGroup(string header, IEnumerable<PhotoTile> tiles) : List<PhotoTile>(tiles)
{
    // Title, not Header: the header template binds it in pages that hold
    // an element named Header, which an x:Bind path would reach first.
    public string Title { get; } = header;
}
