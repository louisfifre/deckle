using System.IO.Enumeration;

namespace Deckle.Folders;

// Reading a OneDrive placeholder's data fetches it from the cloud; list entries only, never open files
internal sealed class FolderReader : FileSystemEnumerator<string>
{
    private readonly SizeNode _node;
    private readonly ScanCounters _counters;
    private readonly CancellationToken _cancel;
    private int _sinceCheck;

    private FolderReader(SizeNode node, EnumerationOptions options, ScanCounters counters, CancellationToken cancel)
        : base(node.Path, options)
    {
        _node = node;
        _counters = counters;
        _cancel = cancel;
    }

    public long LooseBytes { get; private set; }
    public int LooseFiles { get; private set; }

    public int LinksSkipped { get; private set; }
    public int OnlineOnlyFiles { get; private set; }
    public long OnlineOnlyBytes { get; private set; }

    private const FileAttributes OnlineOnly = FileAttributes.Offline | (FileAttributes)0x00040000 | (FileAttributes)0x00400000;

    public static EnumerationOptions OptionsFor(int bufferSize) => new()
    {
        RecurseSubdirectories = false,
        AttributesToSkip = 0,
        IgnoreInaccessible = false,
        ReturnSpecialDirectories = false,
        BufferSize = bufferSize,
    };

    public static bool Read(SizeNode node, EnumerationOptions options, ScanCounters counters,
        CancellationToken cancel, List<string> subfolders, out long looseBytes, out int looseFiles,
        out FolderLeftOut leftOut)
    {
        FolderReader? reader = null;
        try
        {
            reader = new FolderReader(node, options, counters, cancel);
            while (reader.MoveNext()) subfolders.Add(reader.Current);
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
        finally
        {
            looseBytes = reader?.LooseBytes ?? 0;
            looseFiles = reader?.LooseFiles ?? 0;
            leftOut = new FolderLeftOut(reader?.LinksSkipped ?? 0, reader?.OnlineOnlyFiles ?? 0, reader?.OnlineOnlyBytes ?? 0);
            reader?.Dispose();
        }
    }

    protected override bool ShouldIncludeEntry(ref FileSystemEntry entry)
    {
        if (++_sinceCheck == 512)
        {
            _sinceCheck = 0;
            _cancel.ThrowIfCancellationRequested();
        }

        if (entry.IsDirectory)
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0 && IsLink(entry.ToFullPath()))
            {
                _counters.LinkSkipped();
                LinksSkipped++;
                return false;
            }
            return true;
        }

        long size = entry.Length;

        if ((entry.Attributes & OnlineOnly) != 0)
        {
            OnlineOnlyFiles++;
            OnlineOnlyBytes += size;
            return false;
        }

        LooseBytes += size;
        LooseFiles++;
        _counters.FileSeen(size);

        HeaviestFiles heap = _node.Heaviest!;
        if (heap.Accepts(size))
        {
            var file = new HeavyFile(entry.FileName.ToString(), entry.ToFullPath(), size);
            lock (heap) heap.Offer(file);
        }
        return false;
    }

    protected override string TransformEntry(ref FileSystemEntry entry) => entry.FileName.ToString();

    private static bool IsLink(string path)
    {
        try { return new DirectoryInfo(path).LinkTarget is not null; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }
}

internal readonly record struct FolderLeftOut(int Links, int OnlineOnlyFiles, long OnlineOnlyBytes);
