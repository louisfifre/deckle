using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

internal sealed class PhotoDetails
{
    private readonly PropertiesEditor _editor;

    private PhotoDetails(string kind, string title, IReadOnlyList<string> paths, bool large, CaptureReading? reading,
                         PhotoDescriptionSection? description = null, PhotoFile? file = null,
                         TimeSpan? videoDuration = null, bool isVideo = false)
    {
        var sheet = new DetailsSheet(kind, title);
        if (file is not null) sheet.Section(
            FoldersText.Get("Details_Section"),
            (FoldersText.Get("Details_Size"), EntryFormat.Size(file.Size, FoldersText.Culture)),
            (FoldersText.Get("Details_Modified"), EntryFormat.Date(file.Modified, FoldersText.Culture)),
            (FoldersText.Get("Details_Location"), System.IO.Path.GetDirectoryName(file.Path)));

        _editor = new PropertiesEditor(FoldersToolCatalog.ItemProperties, FoldersToolCatalog.MarkQueue, paths);
        _editor.DescriptionShownApart = description is not null && !isVideo;
        _editor.Attach(sheet);
        _editor.PlaceSection(sheet);

        if (isVideo)
        {
            if (videoDuration is { } d) sheet.Section(FoldersText.Get("Photos_Section_Video"),
                (FoldersText.Get("Photos_Video_Duration"), VideoDuration.Text(d)));
            if (videoDuration is not null) _editor.CaptionReadOnly(sheet);
        }
        else if (reading is not null)
        {
            AddCapture(sheet, reading);
            _editor.CaptionReadOnly(sheet);
        }
        if (description is not null) sheet.Section(FoldersText.Get("Photos_Section_Description"), description.Element);

        ((Microsoft.UI.Xaml.Controls.Panel)sheet.Element).Children.Add(new TextBlock
        {
            Text = FoldersText.Get(large ? "Photos_Mark_KeysLarge" : "Photos_Mark_Keys"),
            Style = Resource<Style>("CaptionTextBlockStyle"),
            Foreground = Resource<Brush>("TextFillColorSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(16, 8, 16, 16),
        });
        Element = sheet.Element;
        _ = _editor.LoadAsync();
    }

    public UIElement Element { get; }

    public static PhotoDetails For(PhotoTile tile, CaptureReading? reading,
                                   bool large, int rank, int total, PhotoDescriptions? descriptions)
    {
        string kind = FoldersText.Format("Photos_Kind_Format", KindOf(tile.Photo),
            EntryFormat.Size(tile.Photo.Size, FoldersText.Culture));
        if (large) kind = FoldersText.Format("Photos_KindRank_Format", kind, rank, total);
        PhotoDescriptionSection? description = descriptions is null ? null : new PhotoDescriptionSection(descriptions, tile.Photo);
        return new PhotoDetails(kind, tile.Name, [tile.Photo.Path], large, reading, description, tile.Photo,
                                tile.Duration, tile.IsVideo);
    }

    public static PhotoDetails ForMany(IReadOnlyList<PhotoTile> tiles)
    {
        long bytes = tiles.Sum(t => t.Photo.Size);
        return new PhotoDetails(
            FoldersText.Format("Photos_ManyKind_Format", EntryFormat.Size(bytes, FoldersText.Culture)),
            FoldersText.Format("Photos_ManyTitle_Format", tiles.Count),
            [.. tiles.Select(t => t.Photo.Path)], large: false, reading: null);
    }

    internal PropertiesEditor Editor => _editor;

    public void Refresh() => _ = _editor.RefreshAsync();

    private static string KindOf(PhotoFile photo)
    {
        if (photo.IsRaw) return FoldersText.Get("Photos_Kind_Raw");
        string extension = System.IO.Path.GetExtension(photo.Name).TrimStart('.').ToUpperInvariant();
        return extension switch
        {
            "JPG" or "JPEG" or "JFIF" => "JPEG",
            "TIF" => "TIFF",
            "HIF" => "HEIF",
            _ => extension,
        };
    }

    private static void AddCapture(DetailsSheet sheet, CaptureReading reading)
    {
        string title = FoldersText.Get("Photos_Section_Capture");
        CaptureData data = reading.Data;
        if (!reading.Succeeded || data.IsEmpty)
        {
            sheet.Section(title, new TextBlock
            {
                Text = FoldersText.Get(reading.Succeeded ? "Photos_Capture_None" : "Photos_Capture_Unreadable"),
                Style = Resource<Style>("CaptionTextBlockStyle"),
                Foreground = Resource<Brush>("TextFillColorSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap,
            });
            return;
        }
        sheet.Section(title,
            (FoldersText.Get("Photos_Capture_Taken"), CaptureDataFormat.Taken(data, FoldersText.Culture)),
            (FoldersText.Get("Photos_Capture_Camera"), CaptureDataFormat.Camera(data)),
            (FoldersText.Get("Photos_Capture_Lens"), CaptureDataFormat.Lens(data, FoldersText.Culture)),
            (FoldersText.Get("Photos_Capture_Exposure"), CaptureDataFormat.Exposure(data, FoldersText.Culture)),
            (FoldersText.Get("Photos_Capture_Place"), CaptureDataFormat.Place(data, FoldersText.Culture)));
    }

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}
