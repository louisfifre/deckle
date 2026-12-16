namespace Deckle.Paste;

public sealed class PasteHistory
{
    public const int Capacity = 100;

    private readonly List<PasteEntry> _entries = [];

    public IReadOnlyList<PasteEntry> Entries => _entries;

    public void Add(IReadOnlyList<PasteEntry> paste)
    {
        ArgumentNullException.ThrowIfNull(paste);
        _entries.InsertRange(0, paste);
        if (_entries.Count > Capacity) _entries.RemoveRange(Capacity, _entries.Count - Capacity);
    }

    public void Clear() => _entries.Clear();

    public static IReadOnlyList<PasteEntry> RowsFor(PasteContent content, PasteSaveResult result, Func<string, bool>? isFolder = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(result);
        isFolder ??= Directory.Exists;

        var rows = new List<PasteEntry>(result.SavedPaths.Count + 1);
        if (!result.Succeeded)
            rows.Add(PasteEntry.Problem(PasteEntryKind.NotSaved, result.Error ?? PasteSaveErrors.WriteFailed));

        foreach (string path in result.SavedPaths)
        {
            string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            rows.Add(content switch
            {
                PastedImage => PasteEntry.Image(name),
                PastedText text => PasteEntry.Text(name, text.Text),
                _ => PasteEntry.File(name, PasteFileKinds.Of(name, isFolder(path))),
            });
        }
        return rows;
    }
}
