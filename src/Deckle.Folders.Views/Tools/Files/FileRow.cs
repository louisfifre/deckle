using System.ComponentModel;
using Deckle.FolderMap;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// One item of the file tool, the same object in its three displays, its texts
// formatted once when the folder is read. What comes from the shell comes
// later and may never come (IFileIconProvider): the item shows a neutral
// glyph until its type's icon is handed back, and in the gallery its type's
// icon until the picture of its content is, or for a text file the beginning
// of its text (TextPreviewReader). Each is asked for when a display
// realizes the item's container, at the size that display draws it, so a
// folder of thousands of items asks only for those on screen; the picture is
// let go when the container is recycled, the icons, shared per type by the
// provider's cache, are kept.
internal sealed class FileRow : INotifyPropertyChanged
{
    private FileMark _mark;
    private ImageSource? _icon;
    private ImageSource? _largeIcon;
    private ImageSource? _tileIcon;
    private ImageSource? _thumbnail;
    private ImageSource? _largeThumbnail;
    private string? _poster;
    private bool _posterLooked;
    private bool _hideExtension;
    private string? _previewText;
    private CancellationTokenSource? _loading;
    private FileListDisplay _loadingDisplay;
    private string _size;
    private bool _measuring;
    private long? _bytes;
    private double? _share;
    private string _warning = "";

    public FileRow(FolderEntry entry, FileMark mark = FileMark.None)
    {
        Entry = entry;
        _mark = entry.IsFolder ? FileMark.None : mark;
        Glyph = entry.IsFolder ? FoldersGlyphs.Folder : FoldersGlyphs.File;
        Modified = EntryFormat.Date(entry.Modified, FoldersText.Culture);
        // A folder's size is known only when this session measured it (Sizes,
        // or the details panel); unknown stays blank (dictation D4).
        long? known = entry.Size ?? (entry.IsFolder && FolderSizes.TryGet(entry.Path, out long measured) ? measured : null);
        _size = known is long bytes ? EntryFormat.Size(bytes, FoldersText.Culture) : "";
        Kind = FileDetails.Kind(entry);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public FolderEntry Entry { get; }
    public string Name => Entry.Name;

    // The name under a gallery tile: the whole name, or without its extension
    // when the person hides them (ViewProperties.HideExtensions). Everything
    // else keeps Name.
    public string GalleryName => EntryFormat.NameShown(Entry.Name, Entry.IsFolder, _hideExtension);

    public void SetHideExtension(bool hide)
    {
        if (_hideExtension == hide) return;
        _hideExtension = hide;
        Notify(nameof(GalleryName));
    }
    public string Glyph { get; }
    public string Modified { get; }

    // The size column's text: a file's size; a folder's is blank in the file
    // tool, and in Sizes its measured size once there is one (Measure).
    public string Size => _size;

    // The type as File Explorer names it ("PDF File", "File folder").
    public string Kind { get; }

    // ── The properties the views show ─────────────────────────────────────
    //
    // The list shows the properties the person chose as columns and the large
    // rows as one line under the name (ViewProperties). A value is text read
    // here: the ones the listing holds at once; Mark, which the row keeps; and
    // the ones the property store holds (Tags, Description, the person's own),
    // which come later, off the UI thread (SetStored), and are empty until
    // then. A cell or the line is told by "Values" and by the property that
    // changed.

    private Dictionary<string, string>? _stored;
    private IReadOnlyList<string> _lineIds = [];

    // The store's values are read per generation: a change of the item starts
    // another, and a read of an older one that comes back late is dropped.
    private int _storedGeneration;
    private int _storedReadGeneration = -1;

    // Whether the store's values were read since the item last changed.
    public bool StoredRead => _storedReadGeneration == _storedGeneration;

    public int StoredGeneration => _storedGeneration;

    // The generation a read was started for; -1 before any.
    public int StoredRequested { get; set; } = -1;

    // The text of a property for this row, empty when it has none.
    public string ValueOf(string id) => id switch
    {
        ViewPropertyId.Modified => Modified,
        ViewPropertyId.Type => Kind,
        ViewPropertyId.Size => _size,
        ItemProperty.MarkId => MarkWord,
        _ => _stored is not null && _stored.TryGetValue(id, out string? text) ? text : "",
    };

    // Hands over what the property store holds for the row, per property id.
    public void SetStored(Dictionary<string, string> values, int generation)
    {
        if (generation != _storedGeneration) return;
        _stored = values;
        _storedReadGeneration = generation;
        Notify("Values");
    }

    // The item changed in the store: what was read stays shown until the
    // next read replaces it.
    public void ForgetStored() => _storedGeneration++;

    // The ids of the properties the large rows' line shows, in order.
    public void SetLineProperties(IReadOnlyList<string> ids)
    {
        _lineIds = ids;
        Notify(nameof(Line));
    }

    // The large rows' line under the name: the chosen properties that have a
    // value, joined by " · ".
    public string Line => string.Join(
        FoldersText.Get("Files_Summary_Separator"), _lineIds.Select(ValueOf).Where(v => v.Length > 0));

    // The mark of a file, kept by the store and shown beside its name or on
    // its picture; a folder carries none. The word is shown with the sign so
    // that it reads with colours off, and the row's accessible name says it.
    public FileMark Mark
    {
        get => _mark;
        set
        {
            if (Entry.IsFolder || _mark == value) return;
            _mark = value;
            Notify(nameof(Mark), nameof(MarkVisibility), nameof(MarkGlyph), nameof(MarkWord), nameof(AccessibleName));
        }
    }

    // ── Sizes ─────────────────────────────────────────────────────────────
    //
    // The same item, in the list Sizes shows, with two cells more: its size
    // and its share of the folder's total. Both are there from the start and
    // grey while they are not known (a placeholder in the cell, so when the
    // value comes only that cell changes and nothing moves; spec, Window 9).
    // A file's size is known at once, a folder's when the measure reaches it;
    // the share, when the total is. Rows of the file tool never measure: the
    // cells stay collapsed and the size column is as it always was.

    // Turns the cells on for a row of Sizes.
    public void StartMeasuring()
    {
        if (_measuring) return;
        _measuring = true;
        if (!Entry.IsFolder) _bytes = Entry.Size;
        // Sizes shows only what its own measure reached.
        else _size = "";
        Notify(nameof(ShareVisibility), nameof(SizePending), nameof(SizePlaceholderVisibility), nameof(SizeTextVisibility),
            nameof(SharePlaceholderVisibility), nameof(ShareBarVisibility), nameof(AccessibleName));
    }

    // The bytes the sort by size uses, set once the measure ends: while it
    // runs the folders keep their place (Sizes re-sorts once, at the end).
    public long? SortBytes { get; set; }

    // The entry as the sort sees it: the folder's measured size once Sizes
    // has set it, the entry itself otherwise.
    public FolderEntry SortEntry => Entry.IsFolder && SortBytes is long bytes ? Entry with { Size = bytes } : Entry;

    public long? Bytes => _bytes;

    // A folder's measured size, null while it is not measured.
    public void SetBytes(long? bytes, string warning)
    {
        if (!_measuring) return;
        if (_bytes != bytes)
        {
            _bytes = bytes;
            _size = bytes is long b ? EntryFormat.Size(b, FoldersText.Culture) : "";
            Notify(nameof(Size), nameof(SizePending), nameof(SizePlaceholderVisibility), nameof(SizeTextVisibility), nameof(AccessibleName));
        }
        if (_warning != warning)
        {
            _warning = warning;
            Notify(nameof(Warning), nameof(WarningVisibility), nameof(AccessibleName));
        }
    }

    // The share of the folder's total, between 0 and 1; null while the total
    // (or this row's own size) is not known.
    public void SetShare(double? share)
    {
        if (!_measuring || _share == share) return;
        _share = share;
        Notify(nameof(Share), nameof(SharePercent), nameof(SharePlaceholderVisibility), nameof(ShareBarVisibility));
    }

    public bool SizePending => _measuring && _bytes is null;

    public Visibility ShareVisibility => _measuring ? Visibility.Visible : Visibility.Collapsed;

    public Visibility SizePlaceholderVisibility => SizePending ? Visibility.Visible : Visibility.Collapsed;

    public Visibility SizeTextVisibility => SizePending ? Visibility.Collapsed : Visibility.Visible;

    public Visibility SharePlaceholderVisibility => _measuring && _share is null ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ShareBarVisibility => _measuring && _share is not null ? Visibility.Visible : Visibility.Collapsed;

    public double Share => _share ?? 0;

    public string SharePercent => _share is double share ? share.ToString("P0", FoldersText.Culture) : "";

    // Said when folders beneath this one could not be read: its size leaves
    // them out, and the row says so instead of hiding it.
    public string Warning => _warning;

    public Visibility WarningVisibility => _warning.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    public Visibility MarkVisibility => _mark == FileMark.None ? Visibility.Collapsed : Visibility.Visible;

    public string MarkGlyph => _mark == FileMark.Delete ? PhotoGlyphs.Delete : PhotoGlyphs.Keep;

    public string MarkWord => _mark switch
    {
        FileMark.Keep => FoldersText.Get("Marks_Keep"),
        FileMark.Delete => FoldersText.Get("Marks_Delete"),
        _ => "",
    };

    // What a screen reader says for the row: its name, then its mark.
    public string AccessibleName
    {
        get
        {
            string name = _mark == FileMark.None ? Name : FoldersText.Format("Files_Row_Mark_Format", Name, MarkWord);
            if (!_measuring || _size.Length == 0) return name;
            string text = FoldersText.Format("Sizes_Row_Automation_Format", name, _size);
            return _warning.Length == 0 ? text : $"{text}, {_warning}";
        }
    }

    // The list's 16-pixel icon.
    public ImageSource? Icon
    {
        get => _icon;
        private set => Set(ref _icon, value, nameof(Icon), nameof(GlyphVisibility));
    }

    public Visibility GlyphVisibility => _icon is null ? Visibility.Visible : Visibility.Collapsed;

    // The large rows' 32-pixel icon.
    public ImageSource? LargeIcon
    {
        get => _largeIcon;
        private set => Set(ref _largeIcon, value, nameof(LargeIcon), nameof(LargeGlyphVisibility));
    }

    public Visibility LargeGlyphVisibility => _largeIcon is null && _largeThumbnail is null ? Visibility.Visible : Visibility.Collapsed;

    // The large rows' picture of a photo or a video, or of a folder's poster,
    // in the same 32-pixel cell as the icon: the icon stays until it arrives,
    // so the row never changes height.
    public ImageSource? LargeThumbnail
    {
        get => _largeThumbnail;
        private set => Set(ref _largeThumbnail, value, nameof(LargeThumbnail), nameof(LargeGlyphVisibility), nameof(LargeIconVisibility));
    }

    public Visibility LargeIconVisibility => _largeThumbnail is null ? Visibility.Visible : Visibility.Collapsed;

    // Photos and videos show their own picture in the large rows, where the
    // shell has one to give (a format it cannot draw, a phone's HEIC without
    // the codec, keeps its icon: the same answer as the gallery's).
    private static bool HasOwnPicture(string path) =>
        MapFileFamilies.Of(path) is MapFileFamily.Images or MapFileFamily.Videos;

    // The path of the picture that stands for the item: a folder's poster,
    // looked for once off the UI thread, or a photo or a video itself; null
    // when it has none.
    private async Task<string?> PicturePathAsync(CancellationToken token)
    {
        if (!Entry.IsFolder) return HasOwnPicture(Entry.Path) ? Entry.Path : null;
        if (!_posterLooked)
        {
            string folder = Entry.Path;
            string? found = await Task.Run(() => FolderPoster.Find(folder), token);
            if (token.IsCancellationRequested) return null;
            _poster = found;
            _posterLooked = true;
        }
        return _poster;
    }

    // The gallery's type icon, shown while there is no picture of the
    // content, and kept when there never is one.
    public ImageSource? TileIcon
    {
        get => _tileIcon;
        private set => Set(ref _tileIcon, value, nameof(TileIcon), nameof(TileGlyphVisibility));
    }

    public ImageSource? Thumbnail
    {
        get => _thumbnail;
        private set => Set(ref _thumbnail, value, nameof(Thumbnail), nameof(TileGlyphVisibility), nameof(TileIconVisibility));
    }

    // The beginning of a Markdown or plain-text file, shown on its tile in
    // place of a picture (TextPreviewReader).
    public string? PreviewText
    {
        get => _previewText;
        private set
        {
            if (_previewText == value) return;
            _previewText = value;
            Notify(nameof(PreviewText), nameof(PreviewTextVisibility), nameof(TileGlyphVisibility), nameof(TileIconVisibility));
        }
    }

    // Monospace for a code or data file, the type ramp's own font for prose.
    private static readonly Microsoft.UI.Xaml.Media.FontFamily MonospaceFont = new("Cascadia Mono, Consolas");

    public Microsoft.UI.Xaml.Media.FontFamily PreviewFontFamily =>
        !Entry.IsFolder && TextPreviewReader.IsCode(Entry.Path)
            ? MonospaceFont
            : (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["ContentControlThemeFontFamily"];

    public Visibility PreviewTextVisibility => _previewText is null ? Visibility.Collapsed : Visibility.Visible;

    private bool HasPreview => _thumbnail is not null || _previewText is not null;

    public Visibility TileGlyphVisibility => _tileIcon is null && !HasPreview ? Visibility.Visible : Visibility.Collapsed;

    public Visibility TileIconVisibility => HasPreview ? Visibility.Collapsed : Visibility.Visible;

    // Called on the UI thread when a display realizes the item's container.
    // pixelSize is the display's image cell in physical pixels; the gallery
    // passes the picture's too. A null answer keeps what is shown; a failure
    // is the seam's to log.
    public async Task LoadAsync(IFileIconProvider icons, FileListDisplay display, int pixelSize, int thumbnailPixelSize)
    {
        _loading?.Cancel();
        var loading = new CancellationTokenSource();
        _loading = loading;
        _loadingDisplay = display;
        CancellationToken token = loading.Token;
        try
        {
            switch (display)
            {
                case FileListDisplay.List when _icon is null:
                    Icon = await icons.GetAsync(Entry.Path, Entry.IsFolder, pixelSize, token);
                    break;
                case FileListDisplay.LargeRows when _largeIcon is null:
                    LargeIcon = await icons.GetAsync(Entry.Path, Entry.IsFolder, pixelSize, token);
                    await LoadLargePictureAsync(icons, pixelSize, token);
                    break;
                case FileListDisplay.LargeRows:
                    await LoadLargePictureAsync(icons, pixelSize, token);
                    break;
                case FileListDisplay.Gallery:
                    if (_tileIcon is null) TileIcon = await icons.GetAsync(Entry.Path, Entry.IsFolder, pixelSize, token);
                    // A folder shows its poster when it holds one, as File
                    // Explorer does; none, it keeps its icon.
                    if (Entry.IsFolder)
                    {
                        if (_thumbnail is not null) break;
                        string? poster = await PicturePathAsync(token);
                        if (poster is null || token.IsCancellationRequested) break;
                        ImageSource? picture = await icons.GetThumbnailAsync(poster, thumbnailPixelSize, token);
                        if (!token.IsCancellationRequested && picture is not null) Thumbnail = picture;
                        break;
                    }
                    // A text file shows its beginning, read off the UI thread;
                    // the shell has no picture of it to ask for.
                    if (!Entry.IsFolder && TextPreviewReader.Previews(Entry.Path))
                    {
                        if (_previewText is not null || token.IsCancellationRequested) break;
                        string path = Entry.Path;
                        string? text = await Task.Run(() => TextPreviewReader.Read(path), token);
                        if (!token.IsCancellationRequested && text is not null) PreviewText = text;
                    }
                    else if (!Entry.IsFolder && _thumbnail is null && !token.IsCancellationRequested)
                    {
                        ImageSource? picture = await icons.GetThumbnailAsync(Entry.Path, thumbnailPixelSize, token);
                        if (!token.IsCancellationRequested && picture is not null) Thumbnail = picture;
                    }
                    break;
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task LoadLargePictureAsync(IFileIconProvider icons, int pixelSize, CancellationToken token)
    {
        if (_largeThumbnail is not null) return;
        string? path = await PicturePathAsync(token);
        if (path is null || token.IsCancellationRequested) return;
        ImageSource? picture = await icons.GetThumbnailAsync(path, pixelSize, token);
        if (!token.IsCancellationRequested && picture is not null) LargeThumbnail = picture;
    }

    // A display's container went back to the recycle queue, or the display
    // was left: what that display was asking for is dropped, and the gallery's
    // picture let go. A load another display started meanwhile is not its to
    // stop.
    public void Release(FileListDisplay display)
    {
        if (_loadingDisplay == display)
        {
            _loading?.Cancel();
            _loading = null;
        }
        if (display == FileListDisplay.LargeRows && _largeThumbnail is not null) LargeThumbnail = null;
        if (display == FileListDisplay.Gallery)
        {
            if (_thumbnail is not null) Thumbnail = null;
            if (_previewText is not null) PreviewText = null;
        }
    }

    private void Set(ref ImageSource? field, ImageSource? value, params string[] properties)
    {
        if (ReferenceEquals(field, value)) return;
        field = value;
        Notify(properties);
    }

    private static readonly HashSet<string> ValueProperties =
        [nameof(Size), nameof(MarkWord), "Values"];

    private void Notify(params string[] properties)
    {
        foreach (string property in properties)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        if (_lineIds.Count > 0 && properties.Any(ValueProperties.Contains))
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Line)));
    }
}

// The three displays of one folder, chosen at the bottom right of the file
// tool (spec, Window: "a compact list, large rows, a gallery"; boards 12.18,
// 12.16, 12.17).
public enum FileListDisplay
{
    List,
    LargeRows,
    Gallery,
}
