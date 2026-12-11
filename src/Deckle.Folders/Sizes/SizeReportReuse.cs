using Deckle.Core;

namespace Deckle.Folders;

public static class SizeReportReuse
{
    public static SizeReport? For(string place, bool refresh, SizeReport? shown, SizeReport? lastComplete)
    {
        if (refresh) return null;
        if (shown is { State: SizeScanState.Completed or SizeScanState.Cancelled }
            && FolderPaths.Comparer.Equals(shown.Place, place))
            return shown;
        return lastComplete is { IsComplete: true } ? lastComplete.ForFolder(place) : null;
    }

    public static bool Follows(string place, bool refresh, SizeScan? scan) =>
        !refresh && scan is not null && scan.State != SizeScanState.Failed
        && FolderPaths.Comparer.Equals(scan.Place, place);
}
