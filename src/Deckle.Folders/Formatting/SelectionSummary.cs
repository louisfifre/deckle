using System.Globalization;

namespace Deckle.Folders;

public sealed record SelectionSummary(int Folders, int Files, long FileBytes)
{
    public int Items => Folders + Files;

    public static SelectionSummary Of(IEnumerable<FolderEntry> entries)
    {
        int folders = 0, files = 0;
        long bytes = 0;
        foreach (FolderEntry entry in entries)
        {
            if (entry.IsFolder)
            {
                folders++;
                continue;
            }
            files++;
            bytes += entry.Size ?? 0;
        }
        return new SelectionSummary(folders, files, bytes);
    }

    public SelectionWording Describe(SelectionTexts texts, CultureInfo culture)
    {
        string title = EntryFormat.Count(Items, texts.ItemsOne, texts.ItemsMany, culture);
        var kinds = new List<string>(2);
        if (Folders > 0) kinds.Add(EntryFormat.Count(Folders, texts.FoldersOne, texts.FoldersMany, culture));
        if (Files > 0) kinds.Add(EntryFormat.Count(Files, texts.FilesOne, texts.FilesMany, culture));
        string? size = null;
        if (Files > 0)
        {
            size = EntryFormat.Size(FileBytes, culture);
            if (Folders > 0) size = string.Format(culture, texts.SizeWithoutFolders, size);
        }
        return new SelectionWording(title, string.Join(texts.Separator, kinds), size);
    }
}

public sealed record SelectionTexts(
    string ItemsOne, string ItemsMany,
    string FoldersOne, string FoldersMany,
    string FilesOne, string FilesMany,
    string Separator,
    string SizeWithoutFolders);

public sealed record SelectionWording(string Title, string Kinds, string? Size);
