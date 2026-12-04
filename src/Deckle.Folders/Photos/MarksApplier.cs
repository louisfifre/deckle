using System.Diagnostics;
using Deckle.Core;

namespace Deckle.Folders;

public sealed record PlannedRecycle(PhotoFile Photo, IReadOnlyList<string> Sidecars);

// What "Apply marks…" will do, for the summary the view shows
// before anything moves (12.6): "37 photos go to the Windows Recycle Bin",
// "0.9 GB. Recoverable until the Recycle Bin is emptied.", "160 photos to
// keep: nothing changes on the drive.", "215 unmarked photos: nothing changes."
//
// RecycleBytes counts the photos, as the board's weight does; their sidecars
// weigh a few kilobytes and go with them.
public sealed record MarksPlan(
    string Folder,
    IReadOnlyList<PlannedRecycle> Recycles,
    long RecycleBytes,
    int KeptUnchanged,
    int Unmarked)
{
    // Nothing to apply: the view disables "Apply marks…" (12.22).
    public bool IsEmpty => Recycles.Count == 0;
}

public sealed record RecycleResult(PhotoFile Photo, RecycleOutcome Outcome);

public sealed record MarksOutcome(IReadOnlyList<RecycleResult> Recycles)
{
    public int Recycled => Recycles.Count(r => r.Outcome.Status == RecycleStatus.Recycled);

    // Every photo that did not get what the plan said, for the view to name.
    public IEnumerable<PhotoFile> NotApplied =>
        Recycles.Where(r => r.Outcome.Status != RecycleStatus.Recycled).Select(r => r.Photo);

    // The files that stayed in their folder, each with its reason in words
    // (ApplyFailure). A file destroyed instead of recycled is not one: it is
    // gone, and Destroyed names it for the view to say plainly.
    public IReadOnlyList<ApplyFailure> Failures =>
    [
        .. Recycles
            .Where(r => r.Outcome.Status is not (RecycleStatus.Recycled or RecycleStatus.DeletedForGood))
            .Select(r => new ApplyFailure(r.Photo.Name, ApplyFailure.ReasonOf(r.Outcome))),
    ];

    public IReadOnlyList<string> Destroyed =>
        [.. Recycles.Where(r => r.Outcome.Status == RecycleStatus.DeletedForGood).Select(r => r.Photo.Name)];
}

// Applies the marks of a folder in one step that first shows what will happen
// (spec, Journeys and Behaviours). It works on any list of files, the ones a
// view shows (a PhotoFile is a name, a path, a size and a date, whatever the
// file's type): the files marked "Delete" go to the
// Windows Recycle Bin with their darktable sidecars. The kept and unmarked
// photos do not change (12.6). Renaming by date is its own command
// (PhotoRenamer), on the selection, not part of this step.
//
// After the application, the marks of recycled photos leave the store, the
// kept marks stay (12.22 still counts "160 to keep").
public static class MarksApplier
{
    public static MarksPlan Plan(string folder, IReadOnlyList<PhotoFile> photos, FileMarkStore marks) =>
        Plan(folder, photos, _ => marks);

    // The files of several folders (the Map's items lie in many): one plan, one
    // count, one summed weight. Each file's mark is read in the store of its own
    // folder, through the shared per-folder store the caller gives. The plan's
    // Folder is empty: it belongs to no single folder.
    public static MarksPlan Plan(IReadOnlyList<PhotoFile> photos, Func<string, FileMarkStore> storeOf) =>
        Plan("", photos, storeOf);

    private static string FolderOf(PhotoFile photo) => Path.GetDirectoryName(photo.Path) ?? "";

    private static MarksPlan Plan(string folder, IReadOnlyList<PhotoFile> photos, Func<string, FileMarkStore> storeOf)
    {
        var recycles = new List<PlannedRecycle>();
        int kept = 0;
        int unmarked = 0;
        long bytes = 0;
        foreach (PhotoFile photo in photos)
        {
            switch (storeOf(FolderOf(photo)).MarkOf(photo.Name))
            {
                case FileMark.Delete:
                    recycles.Add(new PlannedRecycle(photo, PhotoSidecars.Of(photo.Path)));
                    bytes += photo.Size;
                    break;
                case FileMark.Keep:
                    kept++;
                    break;
                default:
                    unmarked++;
                    break;
            }
        }

        return new MarksPlan(folder, recycles, bytes, kept, unmarked);
    }

    // Progress counts the photos done, out of Recycles.Count. Blocking work on
    // the disk and the shell: the view runs it off the UI thread, as
    // ExecuteAsync does.
    public static Task<MarksOutcome> ExecuteAsync(MarksPlan plan, FileMarkStore marks, IRecycleBin bin,
                                                  IProgress<int>? progress = null, CancellationToken cancel = default,
                                                  ItemDescriptionStore? descriptions = null, ItemPropertyStore? properties = null) =>
        Task.Run(() => Execute(plan, marks, bin, progress, cancel, descriptions, properties), CancellationToken.None);

    public static Task<MarksOutcome> ExecuteAsync(MarksPlan plan, Func<string, FileMarkStore> storeOf, IRecycleBin bin,
                                                  IProgress<int>? progress = null, CancellationToken cancel = default,
                                                  Func<string, ItemDescriptionStore>? descriptionsOf = null, ItemPropertyStore? properties = null) =>
        Task.Run(() => Execute(plan, storeOf, bin, progress, cancel, descriptionsOf, properties), CancellationToken.None);

    public static MarksOutcome Execute(MarksPlan plan, FileMarkStore marks, IRecycleBin bin,
                                       IProgress<int>? progress = null, CancellationToken cancel = default,
                                       ItemDescriptionStore? descriptions = null, ItemPropertyStore? properties = null) =>
        Execute(plan, _ => marks, bin, progress, cancel, descriptions is null ? null : _ => descriptions, properties);

    // Several folders: the marks of the recycled files leave the store of the
    // folder each one was in; a file that stayed keeps its mark.
    public static MarksOutcome Execute(MarksPlan plan, Func<string, FileMarkStore> storeOf, IRecycleBin bin,
                                       IProgress<int>? progress = null, CancellationToken cancel = default,
                                       Func<string, ItemDescriptionStore>? descriptionsOf = null, ItemPropertyStore? properties = null)
    {
        string runId = Guid.NewGuid().ToString("N")[..8];
        var clock = Stopwatch.StartNew();
        DeckleFoldersSource.Log.MarksApplyStarted(runId, plan.Recycles.Count);

        var recycleResults = new RecycleResult[plan.Recycles.Count];
        if (plan.Recycles.Count > 0)
        {
            bin.Recycle([.. plan.Recycles.Select(r => r.Photo.Path)], (i, outcome) =>
            {
                recycleResults[i] = new RecycleResult(plan.Recycles[i].Photo, outcome);
                progress?.Report(i + 1);
            }, cancel);

            // A sidecar goes only with its photo. Its own outcome is not the
            // person's concern: a leftover .xmp is harmless and is logged by
            // the bin itself when it fails.
            string[] sidecars = [.. plan.Recycles
                .Where((r, i) => recycleResults[i]?.Outcome.Status == RecycleStatus.Recycled)
                .SelectMany(r => r.Sidecars)];
            if (sidecars.Length > 0) bin.Recycle(sidecars, (_, _) => { }, CancellationToken.None);
        }

        IEnumerable<IGrouping<string, PhotoFile>> recycledByFolder = recycleResults
            .Where(r => r?.Outcome.Status == RecycleStatus.Recycled)
            .Select(r => r.Photo)
            .GroupBy(FolderOf, FolderPaths.Comparer);
        foreach (IGrouping<string, PhotoFile> group in recycledByFolder)
        {
            storeOf(group.Key).Settle(group.Select(p => p.Name), []);
            descriptionsOf?.Invoke(group.Key).Settle(group.Select(p => p.Name), []);
            properties?.Removed(group.Select(p => p.Path));
        }

        var outcome = new MarksOutcome(
            [.. recycleResults.Select((r, i) => r ?? new RecycleResult(plan.Recycles[i].Photo, new RecycleOutcome(RecycleStatus.NotDone)))]);
        DeckleFoldersSource.Log.MarksApplyEnded(runId, outcome.Recycled, outcome.NotApplied.Count(), clock.ElapsedMilliseconds);
        return outcome;
    }
}
