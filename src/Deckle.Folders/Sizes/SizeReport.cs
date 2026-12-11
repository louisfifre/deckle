using Deckle.Core;

namespace Deckle.Folders;

public sealed record FolderSizeRow(
    string Name,
    string Path,
    long? Bytes,
    double Share,
    long UnreadableFolders);

public sealed class SizeReport
{
    private readonly SizeNode? _root;

    internal SizeReport(string place, SizeNode? root, SizeScanState state,
        FolderListingFailure placeFailure, DateTimeOffset? finishedAt, TimeSpan elapsed)
    {
        _root = root;
        Place = place;
        State = state;
        PlaceFailure = placeFailure;
        FinishedAt = finishedAt;
        Elapsed = elapsed;

        if (root is null)
        {
            Folders = [];
            Heaviest = [];
            return;
        }

        bool complete = root.IsComplete;
        TotalBytes = complete ? root.Total : root.MeasuredBytes;
        LooseFilesBytes = root.LooseBytes;
        LooseFileCount = root.LooseFiles;
        LooseFilesShare = Share(root.LooseBytes, TotalBytes);
        UnreadableFolders = root.UnreadableBeneath;
        LinksSkipped = root.LinksBeneath;
        OnlineOnlyFiles = root.OnlineOnlyFilesBeneath;
        OnlineOnlyBytes = root.OnlineOnlyBytesBeneath;
        PlaceUnreadable = root.Unreadable;
        Heaviest = root.HeaviestSoFar();

        var rows = new List<FolderSizeRow>(root.Children.Count);
        foreach (SizeNode child in root.Children)
        {
            long? bytes = child.IsComplete ? child.Total : null;
            rows.Add(new FolderSizeRow(child.Name, child.Path, bytes,
                bytes is long b ? Share(b, TotalBytes) : 0, child.UnreadableBeneath));
        }
        rows.Sort(ByBytesThenName);
        Folders = rows;
        MeasuredFolders = rows.Count(r => r.Bytes is not null);
    }

    public string Place { get; }
    public SizeScanState State { get; }
    public bool IsComplete => State == SizeScanState.Completed;

    public FolderListingFailure PlaceFailure { get; }

    public bool PlaceUnreadable { get; }

    public long TotalBytes { get; }
    public long LooseFilesBytes { get; }
    public int LooseFileCount { get; }
    public double LooseFilesShare { get; }
    public IReadOnlyList<FolderSizeRow> Folders { get; }

    public int MeasuredFolders { get; }

    public IReadOnlyList<HeavyFile> Heaviest { get; }

    public long UnreadableFolders { get; }

    public long LinksSkipped { get; }

    public long OnlineOnlyFiles { get; }
    public long OnlineOnlyBytes { get; }

    public DateTimeOffset? FinishedAt { get; }
    public TimeSpan Elapsed { get; }

    public SizeReport? ForFolder(string folder)
    {
        if (_root is null) return null;
        string target = FolderPaths.Normalize(folder);
        if (!FolderPaths.IsInside(_root.Path, target)) return null;
        string relative = System.IO.Path.GetRelativePath(_root.Path, target);
        if (relative == ".") return this;

        SizeNode node = _root;
        foreach (string part in relative.Split(System.IO.Path.DirectorySeparatorChar))
        {
            SizeNode? next = null;
            foreach (SizeNode child in node.Children)
            {
                if (string.Equals(child.Name, part, StringComparison.OrdinalIgnoreCase)) { next = child; break; }
            }
            if (next is null) return null;
            node = next;
        }
        if (!node.KeepsChildren || !node.IsComplete) return null;
        return new SizeReport(node.Path, node, SizeScanState.Completed, FolderListingFailure.None, FinishedAt, Elapsed);
    }

    private static double Share(long part, long whole) => whole <= 0 ? 0 : (double)part / whole;

    private static int ByBytesThenName(FolderSizeRow a, FolderSizeRow b)
    {
        if (a.Bytes != b.Bytes)
        {
            if (a.Bytes is null) return 1;
            if (b.Bytes is null) return -1;
            return b.Bytes.Value.CompareTo(a.Bytes.Value);
        }
        return FolderNameOrder.Comparer.Compare(a.Name, b.Name);
    }
}
