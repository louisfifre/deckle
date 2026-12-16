using Microsoft.UI.Xaml;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal sealed class MapRow
{
    public MapRow(MapItem item, int links, bool nameIsShared, bool kindShown = true, FileMark mark = FileMark.None)
    {
        Mark = mark;
        Item = item;
        KindColumnWidth = kindShown ? MapKindColumnWidth : new GridLength(0);
        KindVisibility = kindShown ? Visibility.Visible : Visibility.Collapsed;
        Glyph = MapKindText.Glyph(item.Kind);
        Kind = MapKindText.Name(item.Kind);
        Links = MapKindText.Count(links);
        Lines = item.Lines is int lines ? MapKindText.Count(lines) : "";
        Tokens = item.EstimatedTokens is int tokens ? MapKindText.Count(tokens) : "";
        Modified = EntryFormat.Date(item.Modified, FoldersText.Culture);
        Place = MapKindText.Place(item);

        string folder = System.IO.Path.GetDirectoryName(Place)?.Replace('\\', '/') ?? "";
        Folder = nameIsShared ? folder : "";
        FolderVisibility = nameIsShared && folder.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public static GridLength MapKindColumnWidth { get; } = new(128);

    public GridLength KindColumnWidth { get; }
    public Visibility KindVisibility { get; }

    public MapItem Item { get; }

    public FileMark Mark { get; }
    public Visibility MarkVisibility => Mark == FileMark.None ? Visibility.Collapsed : Visibility.Visible;
    public string MarkGlyph => Mark == FileMark.Delete ? PhotoGlyphs.Delete : PhotoGlyphs.Keep;
    public string MarkWord => Mark switch
    {
        FileMark.Keep => FoldersText.Get("Marks_Keep"),
        FileMark.Delete => FoldersText.Get("Marks_Delete"),
        _ => "",
    };

    public string Name => Item.Name;
    public string Glyph { get; }
    public string Kind { get; }
    public string Links { get; }
    public string Lines { get; }
    public string Tokens { get; }
    public string Modified { get; }
    public string Place { get; }
    public string Folder { get; }
    public Visibility FolderVisibility { get; }
}
