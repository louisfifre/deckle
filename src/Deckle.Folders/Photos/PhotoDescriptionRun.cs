namespace Deckle.Folders;

public enum PhotoDescriptionRunState
{
    Running,
    Completed,
    Stopped,
    Failed,
}

public sealed class PhotoDescriptionRun
{
    private readonly IReadOnlyList<PhotoFile> _photos;
    private readonly Queue<PhotoFile> _pending;
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly System.Diagnostics.Stopwatch _elapsed = System.Diagnostics.Stopwatch.StartNew();

    internal PhotoDescriptionRun(long id, ItemDescriptionStore store, IReadOnlyList<PhotoFile> photos)
    {
        Id = id;
        Store = store;
        _photos = photos;
        _pending = new Queue<PhotoFile>(photos);
    }

    internal long Id { get; }

    public ItemDescriptionStore Store { get; }

    public string Folder => Store.Folder;

    public int Total => _photos.Count;

    public int Described => Store.CountDescribed(_photos);

    public int Failed { get; private set; }

    public int Skipped { get; private set; }

    public PhotoDescriptionRunState State { get; private set; } = PhotoDescriptionRunState.Running;

    public PhotoDescriptionFailure? SetupFailure { get; private set; }

    public bool IsRunning => State == PhotoDescriptionRunState.Running;

    public Task Completion => _done.Task;

    public event Action<PhotoDescriptionRun>? Changed;

    internal CancellationToken StopToken => _stop.Token;

    internal long ElapsedMs => _elapsed.ElapsedMilliseconds;

    public void Stop()
    {
        if (!IsRunning) return;
        try { _stop.Cancel(); } catch (ObjectDisposedException) { }
    }

    internal PhotoFile? TakeNext()
    {
        while (_pending.TryDequeue(out PhotoFile? photo))
        {
            if (!Store.IsDescribed(photo.Name)) return photo;
            Skipped++;
        }
        return null;
    }

    internal void CountFailed() => Failed++;

    internal void End(PhotoDescriptionRunState state, PhotoDescriptionFailure? setupFailure = null)
    {
        State = state;
        SetupFailure = setupFailure;
        _pending.Clear();
        _elapsed.Stop();
    }

    internal void RaiseChanged()
    {
        Changed?.Invoke(this);
        if (!IsRunning) _done.TrySetResult();
    }
}
