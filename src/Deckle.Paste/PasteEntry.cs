namespace Deckle.Paste;

public sealed record PasteEntry(PasteEntryKind Kind, string Name, string? Detail, PasteFileKind FileKind)
{
    public bool IsProblem => Kind is PasteEntryKind.NotSaved
        or PasteEntryKind.FolderNotChanged or PasteEntryKind.FolderNotRemembered;

    public static PasteEntry Image(string name) =>
        new(PasteEntryKind.Image, name, null, PasteFileKind.Image);

    public static PasteEntry Text(string name, string text) =>
        new(PasteEntryKind.Text, name, PasteExcerpt.Of(text), PasteFileKind.Document);

    public static PasteEntry File(string name, PasteFileKind kind) =>
        new(PasteEntryKind.File, name, null, kind);

    public static PasteEntry Problem(PasteEntryKind kind, string reason)
    {
        var entry = new PasteEntry(kind, "", reason, PasteFileKind.Other);
        if (!entry.IsProblem)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a problem kind.");
        return entry;
    }
}

public enum PasteEntryKind
{
    Image,
    Text,
    File,
    NotSaved,
    FolderNotChanged,
    FolderNotRemembered,
}

public enum PasteFileKind
{
    Other,
    Image,
    Video,
    Audio,
    Document,
    Folder,
}
