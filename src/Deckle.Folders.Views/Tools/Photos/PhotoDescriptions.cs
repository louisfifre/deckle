using Deckle.Core;

namespace Deckle.Folders.Views;

internal sealed class PhotoDescriptions
{
    private readonly PhotoDescriptionQueue _queue;
    private readonly string _moduleDirectory;
    private readonly Func<PhotoDescriptionFailure?> _readiness;
    private readonly Func<Action?> _openSettings;
    private readonly object _lock = new();
    private readonly Dictionary<string, ItemDescriptionStore> _stores = new(FolderPaths.Comparer);
    private readonly Dictionary<string, CancellationTokenSource> _asked = new(FolderPaths.Comparer);
    private readonly Dictionary<string, PhotoDescriptionFailure> _failures = new(FolderPaths.Comparer);

    public PhotoDescriptions(PhotoDescriptionQueue queue, string moduleDirectory,
                             Func<PhotoDescriptionFailure?> readiness, Func<Action?> openSettings)
    {
        _queue = queue;
        _moduleDirectory = moduleDirectory;
        _readiness = readiness;
        _openSettings = openSettings;
    }

    public event Action<string>? PhotoChanged;

    public Action? OpenSettings => _openSettings();

    public int RunsGoingOn => _queue.Runs.Count;

    public Task<PhotoDescriptionFailure?> ReadinessAsync() => Task.Run(_readiness);

    public ItemDescriptionStore StoreOf(string folder)
    {
        lock (_lock)
        {
            if (_stores.TryGetValue(folder, out ItemDescriptionStore? store)) return store;
            store = new ItemDescriptionStore(_moduleDirectory, folder);
            string storeFolder = store.Folder;
            store.Changed += name => PhotoChanged?.Invoke(Path.Combine(storeFolder, name));
            _stores[folder] = store;
            return store;
        }
    }

    public PhotoDescriptionState StateOf(PhotoFile photo)
    {
        ItemDescriptionStore store = StoreOf(FolderOf(photo));
        lock (_lock)
        {
            if (_asked.ContainsKey(photo.Path)) return new PhotoDescriptionState(null, true, null);
            PhotoDescription? description = store.DescriptionOf(photo.Name);
            PhotoDescriptionFailure? failure = _failures.TryGetValue(photo.Path, out var f) ? f : null;
            return new PhotoDescriptionState(description, false, description is null ? failure : null);
        }
    }

    public async Task DescribeAsync(PhotoFile photo)
    {
        ItemDescriptionStore store = StoreOf(FolderOf(photo));
        var stop = new CancellationTokenSource();
        lock (_lock)
        {
            if (_asked.ContainsKey(photo.Path)) return;
            _asked[photo.Path] = stop;
            _failures.Remove(photo.Path);
        }
        PhotoChanged?.Invoke(photo.Path);

        PhotoDescriptionResult result;
        if (await ReadinessAsync() is { } notReady)
        {
            DeckleFoldersSource.Log.PhotoDescriptionNotStarted("photo", notReady.ToString());
            result = PhotoDescriptionResult.Failed(notReady);
        }
        else
        {
            result = await _queue.DescribeOneAsync(store, photo.Name, stop.Token);
        }

        lock (_lock)
        {
            _asked.Remove(photo.Path);
            if (result.Failure is { } failure) _failures[photo.Path] = failure;
        }
        stop.Dispose();
        PhotoChanged?.Invoke(photo.Path);
    }

    public void Stop(PhotoFile photo)
    {
        lock (_lock)
        {
            if (_asked.TryGetValue(photo.Path, out CancellationTokenSource? stop))
            {
                try { stop.Cancel(); } catch (ObjectDisposedException) { }
            }
        }
    }

    public PhotoDescriptionRun? RunOf(string folder) => _queue.RunOf(folder);

    public async Task<(PhotoDescriptionRun? Run, PhotoDescriptionFailure? NotReady)> StartFolderAsync(
        string folder, IReadOnlyList<PhotoFile> photos)
    {
        if (await ReadinessAsync() is { } notReady)
        {
            DeckleFoldersSource.Log.PhotoDescriptionNotStarted("folder", notReady.ToString());
            return (null, notReady);
        }
        return (_queue.StartFolder(StoreOf(folder), photos), null);
    }

    private static string FolderOf(PhotoFile photo) => Path.GetDirectoryName(photo.Path) ?? photo.Path;
}

internal sealed record PhotoDescriptionState(PhotoDescription? Description, bool InProgress, PhotoDescriptionFailure? Failure);
