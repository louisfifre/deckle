namespace Deckle.Folders;

internal sealed class SizeNode
{
    private long _total = -1;
    private long _childBytes;
    private long _filesBeneath;
    private long _foldersBeneath;
    private long _unreadableBeneath;
    private long _linksBeneath;
    private long _onlineOnlyFilesBeneath;
    private long _onlineOnlyBytesBeneath;
    private int _pending;

    private string? _path;

    public SizeNode(string name, string path, SizeNode? parent, bool keepsChildren, int heaviestCapacity)
    {
        Name = name;
        _path = path;
        Parent = parent;
        Depth = parent is null ? 0 : parent.Depth + 1;
        KeepsChildren = keepsChildren;
        Heaviest = new HeaviestFiles(heaviestCapacity);
    }

    public string Name { get; }

    public string Path => Volatile.Read(ref _path) ?? System.IO.Path.Join(Parent!.Path, Name);

    public void ForgetPath()
    {
        if (Parent is not null) Volatile.Write(ref _path, null);
    }
    public SizeNode? Parent { get; }
    public int Depth { get; }
    public bool KeepsChildren { get; }

    public long LooseBytes { get; private set; }
    public int LooseFiles { get; private set; }
    public bool Unreadable { get; private set; }
    public IReadOnlyList<SizeNode> Children { get; private set; } = [];

    public HeaviestFiles? Heaviest { get; private set; }

    public bool IsComplete => Volatile.Read(ref _total) >= 0;
    public long Total => Volatile.Read(ref _total);

    public long MeasuredBytes => LooseBytes + Volatile.Read(ref _childBytes);

    public long FilesBeneath => Volatile.Read(ref _filesBeneath);
    public long FoldersBeneath => Volatile.Read(ref _foldersBeneath);
    public long UnreadableBeneath => Volatile.Read(ref _unreadableBeneath);

    public long LinksBeneath => Volatile.Read(ref _linksBeneath);
    public long OnlineOnlyFilesBeneath => Volatile.Read(ref _onlineOnlyFilesBeneath);
    public long OnlineOnlyBytesBeneath => Volatile.Read(ref _onlineOnlyBytesBeneath);

    public void Read(long looseBytes, int looseFiles, bool unreadable, List<SizeNode> children, FolderLeftOut leftOut)
    {
        _linksBeneath = leftOut.Links;
        _onlineOnlyFilesBeneath = leftOut.OnlineOnlyFiles;
        _onlineOnlyBytesBeneath = leftOut.OnlineOnlyBytes;
        LooseBytes = looseBytes;
        LooseFiles = looseFiles;
        Unreadable = unreadable;
        _filesBeneath = looseFiles;
        _unreadableBeneath = unreadable ? 1 : 0;
        if (KeepsChildren) Children = children;
        Volatile.Write(ref _pending, children.Count + 1);
    }

    public bool Release() => Interlocked.Decrement(ref _pending) == 0;

    public void Complete()
    {
        Volatile.Write(ref _total, LooseBytes + Volatile.Read(ref _childBytes));
    }

    public void Absorb(SizeNode child)
    {
        Interlocked.Add(ref _childBytes, child.Total);
        Interlocked.Add(ref _filesBeneath, child.FilesBeneath);
        Interlocked.Add(ref _foldersBeneath, child.FoldersBeneath + 1);
        Interlocked.Add(ref _unreadableBeneath, child.UnreadableBeneath);
        Interlocked.Add(ref _linksBeneath, child.LinksBeneath);
        Interlocked.Add(ref _onlineOnlyFilesBeneath, child.OnlineOnlyFilesBeneath);
        Interlocked.Add(ref _onlineOnlyBytesBeneath, child.OnlineOnlyBytesBeneath);

        HeaviestFiles? theirs = child.Heaviest;
        if (theirs is not null && Heaviest is { } mine)
        {
            lock (mine) lock (theirs) mine.OfferAll(theirs);
        }
        if (!child.KeepsChildren) child.Heaviest = null;
    }

    public IReadOnlyList<HeavyFile> HeaviestSoFar()
    {
        HeaviestFiles? heap = Heaviest;
        if (heap is null) return [];
        lock (heap) return heap.Descending();
    }
}
