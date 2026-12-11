using System.Diagnostics;
using Deckle.Core;

namespace Deckle.Folders;

public sealed record PlannedRecycle(PhotoFile Photo, IReadOnlyList<string> Sidecars);

public sealed record MarksPlan(
    string Folder,
    IReadOnlyList<PlannedRecycle> Recycles,
    long RecycleBytes,
    int KeptUnchanged,
    int Unmarked)
{
    public bool IsEmpty => Recycles.Count == 0;
}

public sealed record RecycleResult(PhotoFile Photo, RecycleOutcome Outcome);

public sealed record MarksOutcome(IReadOnlyList<RecycleResult> Recycles)
{
    public int Recycled => Recycles.Count(r => r.Outcome.Status == RecycleStatus.Recycled);

    public IEnumerable<PhotoFile> NotApplied =>
        Recycles.Where(r => r.Outcome.Status != RecycleStatus.Recycled).Select(r => r.Photo);

    public IReadOnlyList<ApplyFailure> Failures =>
    [
        .. Recycles
            .Where(r => r.Outcome.Status is not (RecycleStatus.Recycled or RecycleStatus.DeletedForGood))
            .Select(r => new ApplyFailure(r.Photo.Name, ApplyFailure.ReasonOf(r.Outcome))),
    ];

    public IReadOnlyList<string> Destroyed =>
        [.. Recycles.Where(r => r.Outcome.Status == RecycleStatus.DeletedForGood).Select(r => r.Photo.Name)];
}

public static class MarksApplier
{
    public static MarksPlan Plan(string folder, IReadOnlyList<PhotoFile> photos, FileMarkStore marks) =>
        Plan(folder, photos, _ => marks);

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
