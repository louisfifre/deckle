using System.Globalization;
using System.Text;

namespace Deckle.Folders.Cli;

// rename pattern --folder <folder> --files a,b --pattern "<text>" [--start 1]
// [--digits 1] [--confirm]: the named files of a folder renamed by a text with
// tokens, the plan first, the renaming only with --confirm (on a second call),
// as rename apply does. The marks, descriptions, labels and properties of each
// file follow it (PhotoRenamer.Execute, the app's own step).
//
// Tokens: {name} the name without its extension, {ext} the extension without
// its dot, {date} the date taken, else the date modified, as yyyy-MM-dd, {n} a
// counter that starts at --start and goes up by one per file, in the order the
// files are named, written on at least --digits digits. A pattern without {ext}
// keeps each file's extension at the end.
internal static class RenamePatternCommands
{
    public static object Run(CommandContext context)
    {
        string folder = ItemPaths.ExistingFolder(context.Input("folder"));
        string pattern = context.Input("pattern");
        int start = Number(context, "start", 1, minimum: 0, maximum: 999_999_999);
        int digits = Number(context, "digits", 1, minimum: 1, maximum: 9);
        Check(pattern);

        PhotoFile[] files = Named(folder, context.Input("files"));
        (RenamePlan plan, List<object> skipped) = Plan(folder, files, pattern, start, digits, context.Services.TakenOf);

        if (!context.Has("confirm")) return PlanDocument(folder, plan, skipped, applied: false);

        var progress = new SyncProgress(done => context.Progress(done, plan.Renames.Count));
        IReadOnlyList<RenameResult> results = PhotoRenamer.Execute(
            plan,
            new FileMarkStore(context.ModuleDirectory, folder),
            new ItemDescriptionStore(context.ModuleDirectory, folder),
            progress,
            properties: context.Properties());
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
            skipped,
        };
    }

    private static int Number(CommandContext context, string name, int fallback, int minimum, int maximum)
    {
        if (context.Optional(name) is not { } word) return fallback;
        if (!int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value < minimum || value > maximum)
        {
            throw new CommandFailure("Error.NotRenamed", "Reason.NumberInvalid", name, word, minimum, maximum);
        }
        return value;
    }

    // Every {token} is one of the four, every brace closes.
    private static void Check(string pattern)
    {
        if (pattern.Trim().Length == 0) throw new CommandFailure("Error.NotRenamed", "Reason.PatternEmpty");
        for (int i = 0; i < pattern.Length; i++)
        {
            if (pattern[i] == '}') throw new CommandFailure("Error.NotRenamed", "Reason.PatternBrace", pattern);
            if (pattern[i] != '{') continue;
            int close = pattern.IndexOf('}', i);
            if (close < 0) throw new CommandFailure("Error.NotRenamed", "Reason.PatternBrace", pattern);
            string token = pattern[(i + 1)..close];
            if (token is not ("name" or "ext" or "date" or "n"))
            {
                throw new CommandFailure("Error.NotRenamed", "Reason.PatternToken", "{" + token + "}");
            }
            i = close;
        }
    }

    private static PhotoFile[] Named(string folder, string files)
    {
        string[] names = [.. files.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
        if (names.Length == 0) throw new CommandFailure("Error.NotRenamed", "Reason.NoFilesNamed");

        FolderListingResult listing = FolderListing.List(folder);
        if (!listing.Succeeded) throw new CommandFailure("Error.NotRenamed", "Reason.FolderNotListed", folder);
        return [.. names.Select(name =>
        {
            FolderEntry entry = listing.Entries.FirstOrDefault(e => !e.IsFolder && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new CommandFailure("Error.NotRenamed", "Reason.NotAFileOfFolder", name, folder);
            return new PhotoFile(entry.Name, entry.Path, entry.Size ?? 0, entry.Modified);
        })];
    }

    private static (RenamePlan Plan, List<object> Skipped) Plan(
        string folder, PhotoFile[] files, string pattern, int start, int digits, Func<PhotoFile, DateTime?> takenOf)
    {
        var occupied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in Directory.EnumerateFileSystemEntries(folder)) occupied.Add(Path.GetFileName(path));

        var renames = new List<PlannedRename>();
        var skipped = new List<object>();
        for (int i = 0; i < files.Length; i++)
        {
            PhotoFile file = files[i];
            string wanted = Expand(pattern, file, start + i, digits, takenOf(file) ?? file.Modified);
            if (wanted.Equals(file.Name, StringComparison.Ordinal))
            {
                skipped.Add(new { name = file.Name, reason = Wording.Get("Rename.Skip.PatternSame") });
                continue;
            }

            IReadOnlyList<string> sidecars = PhotoSidecars.Of(file.Path);
            string target = wanted;
            List<SidecarRename> sidecarRenames = SidecarsFor(sidecars, file.Name, target);
            for (int counter = 2; IsTaken(target, sidecarRenames, file.Name, occupied); counter++)
            {
                target = PhotoRenameRule.WithCounter(wanted, counter);
                sidecarRenames = SidecarsFor(sidecars, file.Name, target);
            }
            occupied.Add(target);
            foreach (SidecarRename s in sidecarRenames) occupied.Add(s.To);
            renames.Add(new PlannedRename(file, target, sidecarRenames));
        }
        return (new RenamePlan(renames, []), skipped);
    }

    private static string Expand(string pattern, PhotoFile file, int n, int digits, DateTime date)
    {
        string extension = Path.GetExtension(file.Name).TrimStart('.');
        var name = new StringBuilder(pattern)
            .Replace("{name}", Path.GetFileNameWithoutExtension(file.Name))
            .Replace("{ext}", extension)
            .Replace("{date}", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .Replace("{n}", n.ToString("D" + digits, CultureInfo.InvariantCulture))
            .ToString();
        if (!pattern.Contains("{ext}", StringComparison.Ordinal) && extension.Length > 0) name += "." + extension;
        if (name.Trim().Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.') || name.EndsWith(' '))
        {
            throw new CommandFailure("Error.NotRenamed", "Reason.NameInvalid", name, file.Name);
        }
        return name;
    }

    private static List<SidecarRename> SidecarsFor(IReadOnlyList<string> sidecars, string name, string newName) =>
        [.. sidecars.Select(Path.GetFileName).OfType<string>()
            .Select(sidecar => new SidecarRename(sidecar, PhotoSidecars.Renamed(sidecar, name, newName)))];

    private static bool IsTaken(string target, List<SidecarRename> sidecars, string ownName, HashSet<string> occupied) =>
        (!target.Equals(ownName, StringComparison.OrdinalIgnoreCase) && occupied.Contains(target))
        || sidecars.Any(s => !s.To.Equals(s.From, StringComparison.OrdinalIgnoreCase) && occupied.Contains(s.To));

    private static object PlanDocument(string folder, RenamePlan plan, List<object> skipped, bool applied) => new
    {
        folder,
        applied,
        renames = plan.Renames.Select(r => new
        {
            name = r.Photo.Name,
            newName = r.NewName,
            sidecars = r.Sidecars.Select(s => new { from = s.From, to = s.To }).ToArray(),
        }).ToArray(),
        skipped,
    };
}
