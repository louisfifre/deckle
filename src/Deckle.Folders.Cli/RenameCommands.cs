namespace Deckle.Folders.Cli;

// rename plan, rename apply: the photos of a folder renamed by the date they
// were taken (the app's own rule, PhotoRenamer): the plan first, then, only
// with --confirm, the renaming. Sidecars, marks, descriptions and labels
// follow each renamed photo.
internal static class RenameCommands
{
    public static object Plan(CommandContext context)
    {
        (string folder, RenamePlan plan) = Planned(context);
        return PlanDocument(folder, plan, applied: false);
    }

    public static object Apply(CommandContext context)
    {
        (string folder, RenamePlan plan) = Planned(context);
        if (!context.Has("confirm")) return PlanDocument(folder, plan, applied: false);

        var progress = new SyncProgress(done => context.Progress(done, plan.Renames.Count));
        IReadOnlyList<RenameResult> results = PhotoRenamer.Execute(
            plan,
            new FileMarkStore(context.ModuleDirectory, folder),
            new ItemDescriptionStore(context.ModuleDirectory, folder),
            progress);
        context.Properties().Renamed(results
            .Where(r => r.Status == RenameStatus.Renamed)
            .Select(r => (r.Photo.Path, Path.Combine(folder, r.NewName))));

        return new
        {
            folder,
            applied = true,
            renamed = results.Count(r => r.Status == RenameStatus.Renamed),
            files = results.Select(r => new
            {
                name = r.Photo.Name,
                newName = r.NewName,
                status = r.Status.ToString().ToLowerInvariant(),
                reason = Wording.Get($"Rename.Status.{r.Status}"),
            }).ToArray(),
        };
    }

    private static (string Folder, RenamePlan Plan) Planned(CommandContext context)
    {
        string folder = ItemPaths.ExistingFolder(context.Input("folder"));
        PhotoFolderResult listing = PhotoFolder.List(folder);
        if (!listing.Succeeded) throw new CommandFailure("Error.NotRenamed", "Reason.FolderNotListed", folder);

        IReadOnlyList<PhotoFile> photos = listing.Photos;
        if (context.Optional("files") is { } files)
        {
            string[] names = [.. files.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
            if (names.Length == 0) throw new CommandFailure("Error.NotRenamed", "Reason.NoFilesNamed");
            photos = [.. names.Select(name => listing.Photos.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new CommandFailure("Error.NotRenamed", "Reason.NotAPhotoOfFolder", name, folder))];
        }
        return (folder, PhotoRenamer.Plan(folder, photos, context.Services.TakenOf));
    }

    private static object PlanDocument(string folder, RenamePlan plan, bool applied) => new
    {
        folder,
        applied,
        renames = plan.Renames.Select(r => new
        {
            name = r.Photo.Name,
            newName = r.NewName,
            sidecars = r.Sidecars.Select(s => new { from = s.From, to = s.To }).ToArray(),
        }).ToArray(),
        skipped = plan.Skipped.Select(s => new
        {
            name = s.Photo.Name,
            reason = Wording.Get($"Rename.Skip.{s.Reason}"),
        }).ToArray(),
    };
}
