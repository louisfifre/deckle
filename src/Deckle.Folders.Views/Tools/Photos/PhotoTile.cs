using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

internal sealed class PhotoTile : INotifyPropertyChanged
{
    private FileMark _mark;
    private ImageSource? _thumbnail;
    private CancellationTokenSource? _loading;
    private TimeSpan? _duration;
    private Task<TimeSpan?>? _durationReading;

    public PhotoTile(PhotoFile photo, FileMark mark)
    {
        Photo = photo;
        _mark = mark;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public PhotoFile Photo { get; }

    public FileRow Row => _row ??= new FileRow(new FolderEntry(Photo.Name, Photo.Path, false, Photo.Size, Photo.Modified), _mark);

    private FileRow? _row;

    public bool HasRow => _row is not null;
    public string Name => Photo.Name;

    public bool IsVideo => Photo.IsVideo;

    public Visibility VideoVisibility => IsVideo ? Visibility.Visible : Visibility.Collapsed;

    public TimeSpan? Duration
    {
        get => _duration;
        private set
        {
            _duration = value;
            Changed(nameof(Duration));
            Changed(nameof(DurationText));
        }
    }

    public string DurationText => _duration is { } d ? VideoDuration.Text(d) : "";

    public Task<TimeSpan?> EnsureDurationAsync()
    {
        if (!IsVideo) return Task.FromResult<TimeSpan?>(null);
        return _durationReading ??= ReadDurationAsync();
    }

    private async Task<TimeSpan?> ReadDurationAsync()
    {
        TimeSpan? length = await VideoDuration.ReadAsync(Photo.Path, CancellationToken.None);
        Duration = length;
        return length;
    }

    public FileMark Mark
    {
        get => _mark;
        set
        {
            if (_mark == value) return;
            _mark = value;
            if (_row is not null) _row.Mark = value;
            Changed(nameof(Mark));
            Changed(nameof(MarkVisibility));
            Changed(nameof(MarkGlyph));
            Changed(nameof(AccessibleName));
        }
    }

    public Visibility MarkVisibility => _mark == FileMark.None ? Visibility.Collapsed : Visibility.Visible;

    public string MarkGlyph => _mark == FileMark.Delete ? PhotoGlyphs.Delete : PhotoGlyphs.Keep;

    public string AccessibleName => _mark switch
    {
        FileMark.Keep => FoldersText.Format("Photos_Tile_Keep_Format", Name),
        FileMark.Delete => FoldersText.Format("Photos_Tile_Delete_Format", Name),
        _ => Name,
    };

    public ImageSource? Thumbnail
    {
        get => _thumbnail;
        private set
        {
            _thumbnail = value;
            Changed(nameof(Thumbnail));
            Changed(nameof(PlaceholderVisibility));
        }
    }

    public Visibility PlaceholderVisibility => _thumbnail is null ? Visibility.Visible : Visibility.Collapsed;

    public async Task LoadThumbnailAsync(IFileIconProvider icons, int pixelSize)
    {
        if (_thumbnail is not null) return;
        _loading?.Cancel();
        var loading = new CancellationTokenSource();
        _loading = loading;
        try
        {
            ImageSource? image = await icons.GetThumbnailAsync(Photo.Path, pixelSize, loading.Token);
            if (!loading.IsCancellationRequested && image is not null) Thumbnail = image;
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void ReleaseThumbnail()
    {
        _loading?.Cancel();
        _loading = null;
        if (_thumbnail is not null) Thumbnail = null;
    }

    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
