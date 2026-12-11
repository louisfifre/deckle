using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Paste.Views;

// Public because the XAML compiler resolves an x:DataType only for public types.
public sealed class PasteRow
{
    private const string GlyphImage = "\uE91B";
    private const string GlyphVideo = "\uE714";
    private const string GlyphAudio = "\uE8D6";
    private const string GlyphDocument = "\uE8A5";
    private const string GlyphFolder = "\uE8B7";
    private const string GlyphFile = "\uE7C3";

    public PasteRow(PasteEntry entry, ImageSource? thumbnail = null)
    {
        Entry = entry;
        Thumbnail = entry.Kind == PasteEntryKind.Image ? thumbnail : null;

        if (entry.IsProblem)
        {
            Title = PasteText.Get(entry.Kind switch
            {
                PasteEntryKind.FolderNotChanged => "Paste_Row_FolderNotChanged",
                PasteEntryKind.FolderNotRemembered => "Paste_Row_FolderNotRemembered",
                _ => "Paste_Row_NotSaved",
            });
            Detail = PasteText.ForSaveError(entry.Detail);
        }
        else
        {
            Title = entry.Name;
            Detail = string.IsNullOrEmpty(entry.Detail) ? null : entry.Detail;
        }

        Glyph = entry.FileKind switch
        {
            PasteFileKind.Image => GlyphImage,
            PasteFileKind.Video => GlyphVideo,
            PasteFileKind.Audio => GlyphAudio,
            PasteFileKind.Document => GlyphDocument,
            PasteFileKind.Folder => GlyphFolder,
            _ => GlyphFile,
        };

        ThumbnailVisibility = Thumbnail is null ? Visibility.Collapsed : Visibility.Visible;
        ProblemVisibility = entry.IsProblem ? Visibility.Visible : Visibility.Collapsed;
        GlyphVisibility = Thumbnail is null && !entry.IsProblem ? Visibility.Visible : Visibility.Collapsed;
        DetailVisibility = Detail is null ? Visibility.Collapsed : Visibility.Visible;
        ToolTip = entry.IsProblem ? Detail : Title;
    }

    public PasteEntry Entry { get; }
    public ImageSource? Thumbnail { get; }
    public string Glyph { get; }
    public string Title { get; }
    public string? Detail { get; }
    public string? ToolTip { get; }
    public Visibility ThumbnailVisibility { get; }
    public Visibility GlyphVisibility { get; }
    public Visibility ProblemVisibility { get; }
    public Visibility DetailVisibility { get; }

    public string Spoken => Entry.IsProblem
        ? PasteText.Format("Paste_Announce_Problem_Format", Title, Detail)
        : Title;
}
