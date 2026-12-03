using Microsoft.UI.Xaml.Data;

namespace Deckle.Folders.Views;

// One section of the grouped gallery: its tiles, and the header the gallery
// draws above them, the section's name and its count (as the file tool's).
internal sealed class PhotoTileGroup(string header, IEnumerable<PhotoTile> tiles) : List<PhotoTile>(tiles)
{
    public string Header { get; } = header;
}

// The header template's source is the collection view's group, whose Group is
// the PhotoTileGroup.
internal sealed class PhotoGroupHeaderConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        (value as PhotoTileGroup)?.Header ?? "";

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
