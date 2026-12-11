using Deckle.Core;

namespace Deckle.Folders.Views;

internal static class FileRowStored
{
    public static bool IsStoredProperty(string id) =>
        id is not (ViewPropertyId.Name or ViewPropertyId.Modified or ViewPropertyId.Type or ViewPropertyId.Size
            or ItemProperty.MarkId or ListColumn.ShareId);

    public static void Ensure(FileRow row)
    {
        if (row.StoredRead || row.StoredRequested == row.StoredGeneration) return;
        _ = ReadAsync(row);
    }

    private static async Task ReadAsync(FileRow row)
    {
        int generation = row.StoredGeneration;
        row.StoredRequested = generation;
        string path = row.Entry.Path;
        try
        {
            Dictionary<string, string> values = await Task.Run(() => Texts(path));
            row.SetStored(values, generation);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            row.SetStored([], generation);
        }
    }

    private static readonly char[] Lines = [(char)13, (char)10];

    private static Dictionary<string, string> Texts(string path)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (ItemPropertyValue value in FoldersToolCatalog.ItemProperties.Read(path).SelectMany(g => g.Properties))
        {
            if (value.Property.Kind == PropertyKind.Mark) continue;
            texts[value.Property.Id] = value.Property.Kind == PropertyKind.Text
                ? string.Join(' ', (value.Text ?? "").Split(Lines, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                : string.Join(", ", value.Labels);
        }
        return texts;
    }
}
