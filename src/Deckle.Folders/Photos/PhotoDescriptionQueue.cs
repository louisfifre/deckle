using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed class PhotoDescriptionQueue : IDisposable
{
    private readonly IPhotoDescriber _describer;
    private readonly object _lock = new();
    private readonly Queue<SingleRequest> _singles = new();
    private readonly List<PhotoDescriptionRun> _runs = [];
    private readonly CancellationTokenSource _disposed = new();
    private bool _working;
    private long _nextId;

    public PhotoDescriptionQueue(IPhotoDescriber describer) => _describer = describer;

    public IReadOnlyList<PhotoDescriptionRun> Runs
    {
        get { lock (_lock) return [.. _runs]; }
    }

    public PhotoDescriptionRun? RunOf(string folder)
    {
        string normalized = FolderPaths.Normalize(folder);
        lock (_lock) return _runs.FirstOrDefault(r => string.Equals(r.Folder, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public Task<PhotoDescriptionResult> DescribeOneAsync(ItemDescriptionStore store, string fileName, CancellationToken cancellationToken)
    {
        var request = new SingleRequest(Interlocked.Increment(ref _nextId), store, fileName, cancellationToken);
        DeckleFoldersSource.Log.PhotoDescriptionStarted(request.Id);
        lock (_lock)
        {
            if (_disposed.IsCancellationRequested) return Task.FromResult(PhotoDescriptionResult.Failed(PhotoDescriptionFailure.Stopped));
            _singles.Enqueue(request);
            StartWorkerIfIdle();
        }
        return request.Done.Task;
    }

    public PhotoDescriptionRun StartFolder(ItemDescriptionStore store, IReadOnlyList<PhotoFile> photos)
    {
        lock (_lock)
        {
            if (RunOfLocked(store.Folder) is { } going) return going;

            var run = new PhotoDescriptionRun(Interlocked.Increment(ref _nextId), store, [.. photos]);
            if (_disposed.IsCancellationRequested)
            {
                run.End(PhotoDescriptionRunState.Stopped);
                return run;
            }
            DeckleFoldersSource.Log.PhotoDescriptionRunStarted(run.Id, run.Total, run.Described);
            _runs.Add(run);
            StartWorkerIfIdle();
            return run;
        }
    }

    private PhotoDescriptionRun? RunOfLocked(string normalizedFolder) =>
        _runs.FirstOrDefault(r => string.Equals(r.Folder, normalizedFolder, StringComparison.OrdinalIgnoreCase));

    private void StartWorkerIfIdle()
    {
        if (_working) return;
        _working = true;
        _ = Task.Run(WorkAsync);
    }

    private async Task WorkAsync()
    {
        while (true)
        {
            Func<Task>? next;
            var ended = new List<PhotoDescriptionRun>();
            lock (_lock)
            {
                next = TakeNextLocked(ended);
                if (next is null) _working = false;
            }
            foreach (PhotoDescriptionRun run in ended) Finish(run);
            if (next is null) return;
            await next();
        }
    }

    private Func<Task>? TakeNextLocked(List<PhotoDescriptionRun> ended)
    {
        while (_singles.TryDequeue(out SingleRequest? request))
        {
            if (!request.Cancellation.IsCancellationRequested && !_disposed.IsCancellationRequested)
                return () => DescribeSingleAsync(request);
            EndSingle(request, PhotoDescriptionResult.Failed(PhotoDescriptionFailure.Stopped), 0);
        }

        while (_runs.Count > 0)
        {
            PhotoDescriptionRun run = _runs[0];
            if (run.StopToken.IsCancellationRequested || _disposed.IsCancellationRequested)
            {
                EndRunLocked(run, PhotoDescriptionRunState.Stopped, null, ended);
                continue;
            }
            if (run.TakeNext() is { } photo)
            {
                _runs.RemoveAt(0);
                _runs.Add(run);
                return () => DescribeRunPhotoAsync(run, photo);
            }
            EndRunLocked(run, PhotoDescriptionRunState.Completed, null, ended);
        }
        return null;
    }

    private async Task DescribeSingleAsync(SingleRequest request)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(request.Cancellation, _disposed.Token);
        PhotoDescriptionResult result = await DescribeSafelyAsync(Path.Combine(request.Store.Folder, request.FileName), linked.Token);
        if (result.Description is { } description) request.Store.Set(request.FileName, description);
        EndSingle(request, result, sw.ElapsedMilliseconds);
    }

    private static void EndSingle(SingleRequest request, PhotoDescriptionResult result, long elapsedMs)
    {
        string outcome = result.Succeeded ? "Completed" : result.Failure == PhotoDescriptionFailure.Stopped ? "Stopped" : "Failed";
        if (result.Failure is { } failure && failure != PhotoDescriptionFailure.Stopped)
            DeckleFoldersSource.Log.PhotoDescriptionFailed(request.Id, failure.ToString());
        DeckleFoldersSource.Log.PhotoDescriptionEnded(request.Id, outcome, elapsedMs);
        request.Done.TrySetResult(result);
    }

    private async Task DescribeRunPhotoAsync(PhotoDescriptionRun run, PhotoFile photo)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(run.StopToken, _disposed.Token);
        PhotoDescriptionResult result = await DescribeSafelyAsync(photo.Path, linked.Token);

        if (result.Description is { } description) run.Store.Set(photo.Name, description);

        var ended = new List<PhotoDescriptionRun>();
        lock (_lock)
        {
            if (result.Failure == PhotoDescriptionFailure.Stopped)
                EndRunLocked(run, PhotoDescriptionRunState.Stopped, null, ended);
            else if (result.Failure is { } failure && PhotoDescriptionResult.IsSetupFailure(failure))
                EndRunLocked(run, PhotoDescriptionRunState.Failed, failure, ended);
            else if (result.Failure is not null)
                run.CountFailed();
        }
        DeckleFoldersSource.Log.PhotoDescribedDetail(run.Id, result.Failure?.ToString() ?? "Described", sw.ElapsedMilliseconds);
        if (ended.Count > 0) Finish(run);
        else run.RaiseChanged();
    }

    private async Task<PhotoDescriptionResult> DescribeSafelyAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await _describer.DescribeAsync(path, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return PhotoDescriptionResult.Failed(PhotoDescriptionFailure.Stopped);
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.PhotoDescriberFaulted(ExceptionTypeName.Of(ex));
            return PhotoDescriptionResult.Failed(PhotoDescriptionFailure.Other);
        }
    }

    private void EndRunLocked(PhotoDescriptionRun run, PhotoDescriptionRunState state, PhotoDescriptionFailure? failure, List<PhotoDescriptionRun> ended)
    {
        if (!run.IsRunning) return;
        run.End(state, failure);
        _runs.Remove(run);
        ended.Add(run);
    }

    private static void Finish(PhotoDescriptionRun run)
    {
        if (run.SetupFailure is { } failure)
            DeckleFoldersSource.Log.PhotoDescriptionRunAbandoned(run.Id, failure.ToString(), run.Failed);
        else if (run.Failed > 0)
            DeckleFoldersSource.Log.PhotoDescriptionRunPartial(run.Id, run.Failed);
        DeckleFoldersSource.Log.PhotoDescriptionRunEnded(
            run.Id, run.State.ToString(), run.Described, run.Total, run.Failed, run.Skipped, run.ElapsedMs);
        run.RaiseChanged();
    }

    public void Dispose()
    {
        try { _disposed.Cancel(); } catch (ObjectDisposedException) { }
        lock (_lock)
        {
            StartWorkerIfIdle();
        }
    }

    private sealed record SingleRequest(long Id, ItemDescriptionStore Store, string FileName, CancellationToken Cancellation)
    {
        public TaskCompletionSource<PhotoDescriptionResult> Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
