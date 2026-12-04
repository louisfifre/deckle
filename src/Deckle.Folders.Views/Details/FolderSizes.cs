using System.Collections.Concurrent;
using Deckle.Core;

namespace Deckle.Folders.Views;

// The sizes of folders measured in this session, shared by Sizes (which records
// every folder its analysis reaches) and by the Details pane of a folder (which
// reads one, or measures it in the background when none is known; spec,
// Looking at files 7). A size is what the last complete measure found: a
// Refresh in Sizes measures again and records the new one.
internal static class FolderSizes
{
    private static readonly ConcurrentDictionary<string, long> Known = new(FolderPaths.Comparer);

    public static bool TryGet(string folder, out long bytes) => Known.TryGetValue(FolderPaths.Normalize(folder), out bytes);

    public static void Record(string folder, long bytes) => Known[FolderPaths.Normalize(folder)] = bytes;

    // What an analysis that is over holds: the place's total when it ran to
    // the end, and each sub-folder it measured (a stopped analysis keeps the
    // folders it reached; the others stay unknown).
    public static void Record(SizeReport report)
    {
        if (report.State is not (SizeScanState.Completed or SizeScanState.Cancelled)) return;
        if (report.IsComplete) Record(report.Place, report.TotalBytes);
        foreach (FolderSizeRow row in report.Folders)
            if (row.Bytes is long bytes) Record(row.Path, bytes);
    }

    // The size of the folder: the one already known, else measured off the UI
    // thread with the same analysis as Sizes. Null when the measure is stopped
    // (the token), fails, or does not run to the end.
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
