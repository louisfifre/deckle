namespace Deckle.Folders.Cli;

// mark set, mark list.
internal static class MarkCommands
{
    public static object Set(CommandContext context)
    {
        string path = ItemPaths.ExistingFile(context.Input("path"));
        string word = context.Input("mark").Trim();
        FileMark mark = word.ToLowerInvariant() switch
        {
            "keep" => FileMark.Keep,
            "delete" => FileMark.Delete,
            "none" => FileMark.None,
            _ => throw new CommandFailure("Error.MarkNotSet", "Reason.MarkUnknown", word),
        };
        if (!context.Properties().SetMark(path, mark)) throw new CommandFailure("Error.MarkNotSet", "Reason.NoFolderAbove");
        return new { path, mark = Word(mark) };
    }

    public static object List(CommandContext context)
    {
        string folder = ItemPaths.ExistingFolder(context.Input("folder"));
        var store = new FileMarkStore(context.ModuleDirectory, folder);
        string[] names = [.. Directory.EnumerateFiles(folder)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Order(StringComparer.OrdinalIgnoreCase)];
        var marked = names
            .Select(name => (Name: name, Mark: store.MarkOf(name)))
            .Where(file => file.Mark != FileMark.None)
            .Select(file => new { name = file.Name, path = Path.Combine(folder, file.Name), mark = Word(file.Mark) })
            .ToArray();
        int keep = marked.Count(file => file.mark == "keep");
        int delete = marked.Length - keep;
        return new
        {
            folder,
            counts = new { keep, delete, unmarked = names.Length - marked.Length },
            files = marked,
        };
    }

    private static string Word(FileMark mark) => mark.ToString().ToLowerInvariant();
}
