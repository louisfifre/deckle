using Deckle.Core;

namespace Deckle.Folders;

public enum RenameSkipReason
{
    // The file holds no date taken: the rule has nothing to start the name with.
    NoDateTaken,
    // The name already follows the rule.
    AlreadyNamed,
}

public enum RenameStatus
{
    Renamed,
    // The photo was gone when its turn came.
    Missing,
    // Something took the new name since the plan was made; nothing moved.
    TargetTaken,
    // The disk refused; the photo and its sidecars keep their names.
    Failed,
    NotDone,
}

// Names inside the photo's folder, not paths: a renaming never moves a file.
public readonly record struct SidecarRename(string From, string To);

public sealed record PlannedRename(PhotoFile Photo, string NewName, IReadOnlyList<SidecarRename> Sidecars);

public sealed record SkippedRename(PhotoFile Photo, RenameSkipReason Reason);

public sealed record RenamePlan(IReadOnlyList<PlannedRename> Renames, IReadOnlyList<SkippedRename> Skipped)
{
    public static readonly RenamePlan Empty = new([], []);
}

public sealed record RenameResult(PhotoFile Photo, string NewName, RenameStatus Status);

// Renames photos by the date they were taken (PhotoRenameRule), in two steps
// like the application of the marks: a plan the person can read, then its
// execution with one result per photo. Several files in one step (spec,
// Behaviours, "Sorting photos" 10); nothing changes on the disk before the
// person has seen the plan and confirmed it.
public static class PhotoRenamer
{
    // The plan with each date read from the photo's own capture data.
    public static RenamePlan Plan(string folder, IEnumerable<PhotoFile> photos) =>
        Plan(folder, photos, p => CaptureDataReader.Read(p.Path).Data.Taken);

    // takenOf gives each photo's date taken, null when the file holds none.
    // Collisions are resolved against every name in the folder and every name
    // the plan already gave, sidecars included.
    public static RenamePlan Plan(string folder, IEnumerable<PhotoFile> photos, Func<PhotoFile, DateTime?> takenOf)
    {
        var occupied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (string path in Directory.EnumerateFiles(folder)) occupied.Add(Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return RenamePlan.Empty;
        }

        var renames = new List<PlannedRename>();
        var skipped = new List<SkippedRename>();
        foreach (PhotoFile photo in photos.OrderBy(p => p.Name, FolderNameOrder.Comparer))
        {
            if (takenOf(photo) is not { } taken)
            {
                skipped.Add(new SkippedRename(photo, RenameSkipReason.NoDateTaken));
                continue;
            }

            string wanted = PhotoRenameRule.NameFor(photo.Name, taken);
            if (wanted.Equals(photo.Name, StringComparison.Ordinal))
            {
                skipped.Add(new SkippedRename(photo, RenameSkipReason.AlreadyNamed));
                continue;
            }

            IReadOnlyList<string> sidecars = PhotoSidecars.Of(photo.Path);
            string target = wanted;
            List<SidecarRename> sidecarRenames = SidecarsFor(sidecars, photo.Name, target);
            for (int counter = 2; IsTaken(target, sidecarRenames, photo.Name, occupied); counter++)
            {
                target = PhotoRenameRule.WithCounter(wanted, counter);
                sidecarRenames = SidecarsFor(sidecars, photo.Name, target);
            }

            occupied.Add(target);
            foreach (SidecarRename s in sidecarRenames) occupied.Add(s.To);
            renames.Add(new PlannedRename(photo, target, sidecarRenames));
        }
        return new RenamePlan(renames, skipped);
    }

    // Runs the plan in order. A photo moves first, then its sidecars; if a
    // sidecar cannot follow, what moved is put back, so a photo is never
    // parted from its darktable edits. A photo's mark and description follow
    // its new name, and so do its labels and the person's own properties, in
    // the stores given.
    public static IReadOnlyList<RenameResult> Execute(RenamePlan plan, FileMarkStore? marks, ItemDescriptionStore? descriptions = null,
                                                      IProgress<int>? progress = null, CancellationToken cancel = default,
                                                      ItemPropertyStore? properties = null)
    {
        string runId = Guid.NewGuid().ToString("N")[..8];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        DeckleFoldersSource.Log.PhotoRenameStarted(runId, plan.Renames.Count);
        var results = new List<RenameResult>(plan.Renames.Count);
        var moved = new List<(string From, string To)>();
        foreach (PlannedRename rename in plan.Renames)
        {
            RenameStatus status = cancel.IsCancellationRequested ? RenameStatus.NotDone : RenameOne(rename);
            results.Add(new RenameResult(rename.Photo, rename.NewName, status));
            if (status == RenameStatus.Renamed) moved.Add((rename.Photo.Name, rename.NewName));
            progress?.Report(results.Count);
        }
        marks?.Settle([], moved);
        descriptions?.Settle([], moved);
        properties?.Renamed(plan.Renames
            .Where((_, i) => results[i].Status == RenameStatus.Renamed)
            .Select(r => (r.Photo.Path, Path.Combine(Path.GetDirectoryName(r.Photo.Path)!, r.NewName))));
        DeckleFoldersSource.Log.PhotoRenameEnded(runId, moved.Count, results.Count - moved.Count, clock.ElapsedMilliseconds);
        return results;
    }

    private static RenameStatus RenameOne(PlannedRename rename)
    {
        string folder = Path.GetDirectoryName(rename.Photo.Path)!;
        string target = Path.Combine(folder, rename.NewName);
        if (!File.Exists(rename.Photo.Path)) return RenameStatus.Missing;
        if (File.Exists(target) || rename.Sidecars.Any(s => File.Exists(Path.Combine(folder, s.To))))
        {
            DeckleFoldersSource.Log.PhotoRenameFailed("target-taken", "none");
            return RenameStatus.TargetTaken;
        }

        var done = new Stack<(string From, string To)>();
        try
        {
            File.Move(rename.Photo.Path, target);
            done.Push((rename.Photo.Path, target));
            foreach (SidecarRename s in rename.Sidecars)
            {
                string from = Path.Combine(folder, s.From);
                if (!File.Exists(from)) continue;
                string to = Path.Combine(folder, s.To);
                File.Move(from, to);
                done.Push((from, to));
            }
            return RenameStatus.Renamed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleFoldersSource.Log.PhotoRenameFailed("disk", ex.GetType().Name);
            while (done.TryPop(out var step))
            {
                try { File.Move(step.To, step.From); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return RenameStatus.Failed;
        }
    }

    private static List<SidecarRename> SidecarsFor(IReadOnlyList<string> sidecars, string photoName, string newPhotoName) =>
        [.. sidecars.Select(path => Path.GetFileName(path))
                    .Select(name => new SidecarRename(name, PhotoSidecars.Renamed(name, photoName, newPhotoName)))];

    private static bool IsTaken(string target, List<SidecarRename> sidecars, string ownName, HashSet<string> occupied) =>
        (!target.Equals(ownName, StringComparison.OrdinalIgnoreCase) && occupied.Contains(target))
        || sidecars.Any(s => !s.To.Equals(s.From, StringComparison.OrdinalIgnoreCase) && occupied.Contains(s.To));
}
