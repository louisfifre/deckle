using Microsoft.UI.Xaml.Controls;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal sealed partial class FilesView
{
    private readonly string _moduleDirectory;
    private readonly FileMarkQueue _marks;

    private readonly PhotoDescriptions? _descriptions;

    private readonly Dictionary<string, CaptureReading> _readings = new(FolderPaths.Comparer);

    private CancellationTokenSource? _panelLoading;
    private PhotoTile? _photoTile;
    private PhotoDetails? _photoDetails;

    private static bool IsPhoto(FileRow row) => !row.Entry.IsFolder && PhotoFormats.IsPhoto(row.Entry.Name);

    private void ForgetPhotoPanel()
    {
        _panelLoading?.Cancel();
        _panelLoading = null;
        _photoTile = null;
        _photoDetails = null;
    }

    private async Task ShowPhotoDetailsAsync(FileRow row)
    {
        if (_place is not { } place) return;
        var loading = new CancellationTokenSource();
        _panelLoading = loading;

        FolderEntry entry = row.Entry;
        var photo = new PhotoFile(entry.Name, entry.Path, entry.Size ?? 0, entry.Modified);
        string folder = place.Path;
        Task<FileMark> mark = _marks.Run(() => FoldersToolCatalog.MarkStoreOf(folder).MarkOf(photo.Name));
        if (!_readings.TryGetValue(photo.Path, out CaptureReading? reading))
        {
            reading = await Task.Run(() => CaptureDataReader.Read(photo.Path));
            _readings[photo.Path] = reading;
        }
        FileMark current = await mark;
        if (loading.IsCancellationRequested) return;

        var tile = new PhotoTile(photo, current);
        _photoTile = tile;
        _photoDetails = PhotoDetails.For(tile, reading, large: false, rank: 0, total: 0, _descriptions);
        _host.Select(photo.Path, _photoDetails.Element);
    }
}
