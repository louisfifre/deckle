using System.Diagnostics;
using System.IO.Enumeration;
using System.Threading.Channels;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed class SizeScan
{
    private static long s_lastId;

    private readonly SizeScanOptions _options;
    private readonly EnumerationOptions _enumeration;
    private readonly ScanCounters _counters = new();
    private readonly CancellationTokenSource _cancel;
    private readonly Channel<SizeNode> _queue = Channel.CreateUnbounded<SizeNode>(
        new UnboundedChannelOptions { SingleReader = false, SingleWriter = false });
    private readonly Stopwatch _clock = new();
    private readonly TaskCompletionSource _rootDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly long _id = Interlocked.Increment(ref s_lastId);
    private SizeNode? _root;
    private int _state = (int)SizeScanState.Running;
    private FolderListingFailure _placeFailure;
    private DateTimeOffset? _finishedAt;

    private SizeScan(string place, SizeScanOptions options, CancellationToken cancel)
    {
        Place = place;
        _options = options;
        _enumeration = FolderReader.OptionsFor(options.BufferSize);
        _cancel = CancellationTokenSource.CreateLinkedTokenSource(cancel);
    }

    public string Place { get; }

    public SizeScanState State => (SizeScanState)Volatile.Read(ref _state);

    public SizeProgress Progress => _counters.Snapshot(State, _clock.Elapsed);

    public Task<SizeReport> Completion { get; private set; } = null!;

    public static SizeScan Start(string place, SizeScanOptions? options = null, CancellationToken cancel = default)
    {
        options ??= new SizeScanOptions();
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Workers, 1);
        var scan = new SizeScan(FolderPaths.Normalize(place), options, cancel);
        scan.Completion = Task.Run(scan.RunAsync);
        return scan;
    }

    public void Cancel()
    {
        try { _cancel.Cancel(); } catch (ObjectDisposedException) { }
    }

    public SizeReport Snapshot() =>
        new(Place, _root, State, _placeFailure, _finishedAt, _clock.Elapsed);

    private async Task<SizeReport> RunAsync()
    {
        _clock.Start();
        DeckleFoldersSource.Log.SizeScanStarted(_id, _options.Workers);
        SizeScanState outcome;
        try
        {
            outcome = await ScanAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.SizeScanFailed(_id, ExceptionTypeName.Of(ex));
            outcome = SizeScanState.Failed;
        }
        finally
        {
            _queue.Writer.TryComplete();
            _cancel.Dispose();
        }

        _clock.Stop();
        _finishedAt = DateTimeOffset.Now;
        Volatile.Write(ref _state, (int)outcome);

        SizeProgress done = Progress;
        if (done.UnreadableFolders > 0)
            DeckleFoldersSource.Log.SizeScanPartial(_id, done.UnreadableFolders);
        DeckleFoldersSource.Log.SizeScanEnded(_id, outcome.ToString(), done.FoldersSeen, done.FilesSeen,
            done.UnreadableFolders, done.LinksSkipped, (long)done.Elapsed.TotalMilliseconds);
        return Snapshot();
    }

    private async Task<SizeScanState> ScanAsync()
    {
        _placeFailure = PlaceFailure(Place);
        if (_placeFailure != FolderListingFailure.None) return SizeScanState.Failed;

        _root = new SizeNode(FolderPaths.DisplayName(Place), Place, parent: null,
            keepsChildren: true, _options.HeaviestCount);
        _queue.Writer.TryWrite(_root);

        CancellationToken cancel = _cancel.Token;
        var workers = new Task[_options.Workers];
        for (int i = 0; i < workers.Length; i++)
            workers[i] = Task.Run(() => WorkAsync(cancel), CancellationToken.None);

        try
        {
            await _rootDone.Task.WaitAsync(cancel).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }

        _queue.Writer.TryComplete();
        await Task.WhenAll(workers).ConfigureAwait(false);
        return _root.IsComplete ? SizeScanState.Completed : SizeScanState.Cancelled;
    }

    private async Task WorkAsync(CancellationToken cancel)
    {
        var subfolders = new List<string>();
        try
        {
            await foreach (SizeNode node in _queue.Reader.ReadAllAsync(cancel).ConfigureAwait(false))
            {
                if (_options.Gate?.Defer(node.Path, () => _queue.Writer.TryWrite(node)) == true) continue;
                Measure(node, subfolders, cancel);
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _rootDone.TrySetException(ex);
        }
    }

    private void Measure(SizeNode node, List<string> subfolders, CancellationToken cancel)
    {
        subfolders.Clear();
        bool read = FolderReader.Read(node, _enumeration, _counters, cancel, subfolders,
            out long looseBytes, out int looseFiles, out FolderLeftOut leftOut);
        _counters.FolderRead(!read);

        bool childrenKept = node.Depth + 1 <= _options.NavigableDepth;
        string path = node.Path;
        var children = new List<SizeNode>(subfolders.Count);
        foreach (string name in subfolders)
        {
            children.Add(new SizeNode(name, Path.Join(path, name), node, childrenKept, _options.HeaviestCount));
        }
        node.Read(looseBytes, looseFiles, unreadable: !read, children, leftOut);
        node.ForgetPath();
        if (node.Parent is null) _counters.ChildrenKnown(children.Count);

        foreach (SizeNode child in children) _queue.Writer.TryWrite(child);
        Release(node);
    }

    private void Release(SizeNode node)
    {
        SizeNode? current = node;
        while (current is not null && current.Release())
        {
            current.Complete();
            SizeNode? parent = current.Parent;
            if (parent is null)
            {
                _rootDone.TrySetResult();
                return;
            }
            parent.Absorb(current);
            if (parent.Parent is null) _counters.ChildMeasured();
            current = parent;
        }
    }

    private static FolderListingFailure PlaceFailure(string place)
    {
        try
        {
            if (!Directory.Exists(place)) return FolderListingFailure.NotFound;
            using IEnumerator<string> probe = Directory.EnumerateFileSystemEntries(place).GetEnumerator();
            probe.MoveNext();
            return FolderListingFailure.None;
        }
        catch (UnauthorizedAccessException) { return FolderListingFailure.AccessDenied; }
        catch (IOException) { return FolderListingFailure.Unreadable; }
    }
}
