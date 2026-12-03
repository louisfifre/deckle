namespace Deckle.Folders.Cli;

// describe --path <photo> | --folder <folder>: the photos are described by the
// local model the app uses (the same stored choice), one at a time through the
// app's own queue, and each description is stored as written by the model.
// A photo named by --path is described again even if it has a description
// ("Describe again"); a folder's run skips the photos described already, as
// "Describe the folder" does. Progress goes out as {"done":n,"total":m} lines
// before the final document.
internal static class DescribeCommands
{
    public static object Run(CommandContext context)
    {
        if (context.Has("path") == context.Has("folder")) throw new CommandFailure("Error.BadInput", "Reason.PathOrFolder");

        if (context.Has("path"))
        {
            string photo = ItemPaths.Existing(context.Input("path"), out bool isFolder);
            if (isFolder || !PhotoFormats.IsPhoto(photo)) throw new CommandFailure("Error.NotDescribed", "Reason.NotAPhoto", photo);
            return DescribeOne(context, photo);
        }
        return DescribeFolder(context, ItemPaths.ExistingFolder(context.Input("folder")));
    }

    private static object DescribeOne(CommandContext context, string photo)
    {
        string folder = Path.GetDirectoryName(photo)!;
        string name = Path.GetFileName(photo);
        using DescribeKit kit = context.Services.Describe();
        EnsureReady(kit);
        using var queue = new PhotoDescriptionQueue(kit.Describer);
        var store = new ItemDescriptionStore(context.ModuleDirectory, folder);

        context.Progress(0, 1);
        PhotoDescriptionResult result = queue.DescribeOneAsync(store, name, CancellationToken.None).GetAwaiter().GetResult();
        if (result.Failure is { } failure) throw Failure(failure);
        context.Progress(1, 1);
        return new { path = photo, description = result.Description!.Text, model = result.Description.Model };
    }

    private static object DescribeFolder(CommandContext context, string folder)
    {
        PhotoFolderResult listing = PhotoFolder.List(folder);
        if (!listing.Succeeded) throw new CommandFailure("Error.NotDescribed", "Reason.FolderNotListed", folder);

        using DescribeKit kit = context.Services.Describe();
        EnsureReady(kit);
        using var queue = new PhotoDescriptionQueue(kit.Describer);
        var store = new ItemDescriptionStore(context.ModuleDirectory, folder);

        // The run raises Changed on the queue's thread; a line is written only
        // when the count moved.
        int last = -1;
        object gate = new();
        void Report(PhotoDescriptionRun run)
        {
            lock (gate)
            {
                int done = run.Described;
                if (done == last) return;
                last = done;
                context.Progress(done, run.Total);
            }
        }

        PhotoDescriptionRun run = queue.StartFolder(store, listing.Photos);
        run.Changed += Report;
        Report(run);
        run.Completion.GetAwaiter().GetResult();
        Report(run);

        if (run.SetupFailure is { } setup) throw Failure(setup);
        return new
        {
            folder,
            total = run.Total,
            described = run.Described,
            failed = run.Failed,
            skipped = run.Skipped,
        };
    }

    private static void EnsureReady(DescribeKit kit)
    {
        if (kit.Readiness() is { } notReady) throw Failure(notReady);
    }

    private static CommandFailure Failure(PhotoDescriptionFailure failure) =>
        new("Error.NotDescribed", $"Reason.Describe.{failure}");
}
