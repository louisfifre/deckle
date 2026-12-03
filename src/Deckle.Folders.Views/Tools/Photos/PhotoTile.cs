using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// One photo or video of the gallery. Built off the UI thread when the folder is read,
// with the mark the store held then; from there the tile is what the gallery
// shows, and the store follows it in the background (PhotoMarkQueue).
//
// The picture comes later and may never come: the tile shows its placeholder
// until the icon seam hands one back. It is asked for when the gallery
// realizes the tile's container and dropped when the container is recycled,
// so a folder of thousands of photos holds only the pictures on screen.
//
// A video's tile also carries a play sign and, once Windows has said it, the
// video's length; both are asked for with the picture and kept, since a
// length is small and the file does not change under the gallery.
internal sealed class PhotoTile : INotifyPropertyChanged
{
    private PhotoMark _mark;
    private ImageSource? _thumbnail;
    private CancellationTokenSource? _loading;
    private TimeSpan? _duration;
    private Task<TimeSpan?>? _durationReading;

    public PhotoTile(PhotoFile photo, PhotoMark mark)
    {
        Photo = photo;
        _mark = mark;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public PhotoFile Photo { get; }
    public string Name => Photo.Name;

    public bool IsVideo => Photo.IsVideo;

    // The play sign sits on a video's tile alone.
    public Visibility VideoVisibility => IsVideo ? Visibility.Visible : Visibility.Collapsed;

    // The video's length, null while unread or when Windows cannot say.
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

    // Reads the length once, however many places ask: the tile, the strip and
    // the panel. Never throws; the answer is null when there is none.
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

    public PhotoMark Mark
    {
        get => _mark;
        set
        {
            if (_mark == value) return;
            _mark = value;
            Changed(nameof(Mark));
            Changed(nameof(MarkVisibility));
            Changed(nameof(MarkGlyph));
            Changed(nameof(AccessibleName));
        }
    }

    public Visibility MarkVisibility => _mark == PhotoMark.None ? Visibility.Collapsed : Visibility.Visible;

    public string MarkGlyph => _mark == PhotoMark.Delete ? PhotoGlyphs.Delete : PhotoGlyphs.Keep;

    // What a screen reader says for the tile: its name, then its mark.
    public string AccessibleName => _mark switch
    {
        PhotoMark.Keep => FoldersText.Format("Photos_Tile_Keep_Format", Name),
        PhotoMark.Delete => FoldersText.Format("Photos_Tile_Delete_Format", Name),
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

    // Called on the UI thread when the tile's container is realized. A null
    // answer keeps the placeholder; a failure is the seam's to log.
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

    // The container went back to the recycle queue: the picture is let go.
    public void ReleaseThumbnail()
    {
        _loading?.Cancel();
        _loading = null;
        if (_thumbnail is not null) Thumbnail = null;
    }

    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
