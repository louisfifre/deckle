using System.Collections.Concurrent;
using Deckle.Core;

namespace Deckle.Folders.Views;

internal static class FolderSizes
{
    private static readonly ConcurrentDictionary<string, long> Known = new(FolderPaths.Comparer);

    public static bool TryGet(string folder, out long bytes) => Known.TryGetValue(FolderPaths.Normalize(folder), out bytes);

    public static void Record(string folder, long bytes) => Known[FolderPaths.Normalize(folder)] = bytes;

    public static void Record(SizeReport report)
    {
        if (report.State is not (SizeScanState.Completed or SizeScanState.Cancelled)) return;
        if (report.IsComplete) Record(report.Place, report.TotalBytes);
        foreach (FolderSizeRow row in report.Folders)
            if (row.Bytes is long bytes) Record(row.Path, bytes);
    }

    public static async Task<long?> MeasureAsync(string folder, CancellationToken cancellation)
    {
        if (TryGet(folder, out long known)) return known;
        SizeScan scan = SizeScan.Start(folder);
        using CancellationTokenRegistration stop = cancellation.Register(scan.Cancel);
        SizeReport report = await scan.Completion;
        if (cancellation.IsCancellationRequested || !report.IsComplete) return null;
        Record(report);
        return report.TotalBytes;
    }
}
