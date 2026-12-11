using System.ComponentModel;
using Deckle.FolderMap;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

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
        long? known = entry.Size ?? (entry.IsFolder && FolderSizes.TryGet(entry.Path, out long measured) ? measured : null);
        _size = known is long bytes ? EntryFormat.Size(bytes, FoldersText.Culture) : "";
        Kind = FileDetails.Kind(entry);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public FolderEntry Entry { get; }
    public string Name => Entry.Name;

    public string GalleryName => EntryFormat.NameShown(Entry.Name, Entry.IsFolder, _hideExtension);

    public void SetHideExtension(bool hide)
    {
        if (_hideExtension == hide) return;
        _hideExtension = hide;
        Notify(nameof(GalleryName));
    }
    public string Glyph { get; }
    public string Modified { get; }

    public string Size => _size;

    public string Kind { get; }

    private Dictionary<string, string>? _stored;
    private IReadOnlyList<string> _lineIds = [];

    private int _storedGeneration;
    private int _storedReadGeneration = -1;

    public bool StoredRead => _storedReadGeneration == _storedGeneration;

    public int StoredGeneration => _storedGeneration;

    public int StoredRequested { get; set; } = -1;

    public string ValueOf(string id) => id switch
    {
        ViewPropertyId.Modified => Modified,
        ViewPropertyId.Type => Kind,
        ViewPropertyId.Size => _size,
        ItemProperty.MarkId => MarkWord,
        _ => _stored is not null && _stored.TryGetValue(id, out string? text) ? text : "",
    };

    public void SetStored(Dictionary<string, string> values, int generation)
    {
        if (generation != _storedGeneration) return;
        _stored = values;
        _storedReadGeneration = generation;
        Notify("Values");
    }

    public void ForgetStored() => _storedGeneration++;

    public void SetLineProperties(IReadOnlyList<string> ids)
    {
        _lineIds = ids;
        Notify(nameof(Line));
    }

    public string Line => string.Join(
        FoldersText.Get("Files_Summary_Separator"), _lineIds.Select(ValueOf).Where(v => v.Length > 0));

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

    public void StartMeasuring()
    {
        if (_measuring) return;
        _measuring = true;
        if (!Entry.IsFolder) _bytes = Entry.Size;
        else _size = "";
        Notify(nameof(ShareVisibility), nameof(SizePending), nameof(SizePlaceholderVisibility), nameof(SizeTextVisibility),
            nameof(SharePlaceholderVisibility), nameof(ShareBarVisibility), nameof(AccessibleName));
    }

    public long? SortBytes { get; set; }

    public FolderEntry SortEntry => Entry.IsFolder && SortBytes is long bytes ? Entry with { Size = bytes } : Entry;

    public long? Bytes => _bytes;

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

    public ImageSource? Icon
    {
        get => _icon;
        private set => Set(ref _icon, value, nameof(Icon), nameof(GlyphVisibility));
    }

    public Visibility GlyphVisibility => _icon is null ? Visibility.Visible : Visibility.Collapsed;

    public ImageSource? LargeIcon
    {
        get => _largeIcon;
        private set => Set(ref _largeIcon, value, nameof(LargeIcon), nameof(LargeGlyphVisibility));
    }

    public Visibility LargeGlyphVisibility => _largeIcon is null && _largeThumbnail is null ? Visibility.Visible : Visibility.Collapsed;

    public ImageSource? LargeThumbnail
    {
        get => _largeThumbnail;
        private set => Set(ref _largeThumbnail, value, nameof(LargeThumbnail), nameof(LargeGlyphVisibility), nameof(LargeIconVisibility));
    }

    public Visibility LargeIconVisibility => _largeThumbnail is null ? Visibility.Visible : Visibility.Collapsed;

    private static bool HasOwnPicture(string path) =>
        MapFileFamilies.Of(path) is MapFileFamily.Images or MapFileFamily.Videos;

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

    private static readonly Microsoft.UI.Xaml.Media.FontFamily MonospaceFont = new("Cascadia Mono, Consolas");

    public Microsoft.UI.Xaml.Media.FontFamily PreviewFontFamily =>
        !Entry.IsFolder && TextPreviewReader.IsCode(Entry.Path)
            ? MonospaceFont
            : (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["ContentControlThemeFontFamily"];

    public Visibility PreviewTextVisibility => _previewText is null ? Visibility.Collapsed : Visibility.Visible;

    private bool HasPreview => _thumbnail is not null || _previewText is not null;

    public Visibility TileGlyphVisibility => _tileIcon is null && !HasPreview ? Visibility.Visible : Visibility.Collapsed;

    public Visibility TileIconVisibility => HasPreview ? Visibility.Collapsed : Visibility.Visible;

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
                    if (Entry.IsFolder)
                    {
                        if (_thumbnail is not null) break;
                        string? poster = await PicturePathAsync(token);
                        if (poster is null || token.IsCancellationRequested) break;
                        ImageSource? picture = await icons.GetThumbnailAsync(poster, thumbnailPixelSize, token);
                        if (!token.IsCancellationRequested && picture is not null) Thumbnail = picture;
                        break;
                    }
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

public enum FileListDisplay
{
    List,
    LargeRows,
    Gallery,
}
