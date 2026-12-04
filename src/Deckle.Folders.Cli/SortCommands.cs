namespace Deckle.Folders.Cli;

// sort --folder <folder> --apply-marks [--confirm]: the files of the folder
// marked Delete go to the Windows Recycle Bin, with their darktable sidecars
// (MarksApplier, the app's own step), each recoverable. Files marked Keep and
// files without a mark are not touched. Without --confirm nothing moves: the
// command says what would.
internal static class SortCommands
{
    public static object Run(CommandContext context)
    {
        string folder = ItemPaths.ExistingFolder(context.Input("folder"));
        FolderListingResult listing = FolderListing.List(folder);
        if (!listing.Succeeded) throw new CommandFailure("Error.NotSorted", "Reason.FolderNotListed", folder);

        PhotoFile[] files = [.. listing.Entries.Where(e => !e.IsFolder)
            .Select(e => new PhotoFile(e.Name, e.Path, e.Size ?? 0, e.Modified))];
        var marks = new FileMarkStore(context.ModuleDirectory, folder);
        MarksPlan plan = MarksApplier.Plan(folder, files, marks);

        if (!context.Has("confirm"))
        {
            return new
            {
                folder,
                applied = false,
                count = plan.Recycles.Count,
                bytes = plan.RecycleBytes,
                keptUnchanged = plan.KeptUnchanged,
                unmarked = plan.Unmarked,
                wouldRecycle = plan.Recycles.Select(r => new { name = r.Photo.Name, size = r.Photo.Size }).ToArray(),
            };
        }

        var progress = new SyncProgress(done => context.Progress(done, plan.Recycles.Count));
        MarksOutcome outcome = MarksApplier.Execute(plan, marks, context.Services.RecycleBin, progress,
            descriptions: new ItemDescriptionStore(context.ModuleDirectory, folder), properties: context.Properties());
        return new
        {
            folder,
            applied = true,
            recycled = outcome.Recycled,
            keptUnchanged = plan.KeptUnchanged,
            unmarked = plan.Unmarked,
            files = outcome.Recycles.Select(r => new
            {
                name = r.Photo.Name,
                status = r.Outcome.Status.ToString().ToLowerInvariant(),
                reason = Wording.Get($"Sort.Status.{r.Outcome.Status}"),
            }).ToArray(),
        };
    }
}
