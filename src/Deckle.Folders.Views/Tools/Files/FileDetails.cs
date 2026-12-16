using Microsoft.UI.Xaml;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal static class FileDetails
{
    public static UIElement For(FolderEntry entry, string folder, IFoldersToolHost host, CancellationToken cancellation)
    {
        FolderSizeCell? size = entry.IsFolder ? new FolderSizeCell() : null;
        DetailsSheet sheet = Sheet(entry, size);
        var editor = new PropertiesEditor(FoldersToolCatalog.ItemProperties, FoldersToolCatalog.MarkQueue, [entry.Path]);
        editor.Attach(sheet);
        if (size is not null) _ = ShowFolderSizeAsync(size, entry.Path, cancellation);
        _ = FillAsync(sheet, editor, entry, folder, host, cancellation);
        return sheet.Element;
    }

    public static DetailsSheet Sheet(FolderEntry entry, FolderSizeCell? folderSize = null) =>
        new DetailsSheet(Kind(entry), entry.Name)
            .RowsSection(
                FoldersText.Get("Details_Section"),
                (FoldersText.Get("Details_Size"), folderSize?.Element ?? FileValue(entry.Size is long bytes ? EntryFormat.Size(bytes, FoldersText.Culture) : null)),
                (FoldersText.Get("Details_Modified"), FileValue(EntryFormat.Date(entry.Modified, FoldersText.Culture))),
                (FoldersText.Get("Details_Location"), FileValue(System.IO.Path.GetDirectoryName(entry.Path))));

    private static UIElement? FileValue(string? text) => text is null ? null : new Microsoft.UI.Xaml.Controls.TextBlock
    {
        Text = text,
        Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
        TextWrapping = TextWrapping.Wrap,
        IsTextSelectionEnabled = true,
    };

    private static async Task ShowFolderSizeAsync(FolderSizeCell cell, string path, CancellationToken cancellation)
    {
        try
        {
            long? bytes = await FolderSizes.MeasureAsync(path, cancellation);
            if (bytes is long known && !cancellation.IsCancellationRequested) cell.Show(known);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public static string Kind(FolderEntry entry)
    {
        if (entry.IsFolder) return FoldersText.Get("Kind_Folder");
        return EntryFormat.TypeExtension(entry.Name) is { } extension
            ? FoldersText.Format("Kind_File_Format", extension)
            : FoldersText.Get("Kind_File");
    }

    private static async Task FillAsync(
        DetailsSheet sheet, PropertiesEditor editor, FolderEntry entry, string folder, IFoldersToolHost host, CancellationToken cancellation)
    {
        string path = entry.Path;

        FileReading reading = FileReading.None;
        if (!entry.IsFolder)
        {
            try
            {
                reading = await Task.Run(() => FileReading.ReadAsync(path, folder, cancellation), cancellation);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
        if (cancellation.IsCancellationRequested) return;

        MapInventory? map = reading.ListsLinks ? host.RememberedMap(folder) : null;

        FileDetailsSections.AddHeader(sheet, reading.Header);
        editor.PlaceSection(sheet);
        FileDetailsSections.AddSong(sheet, reading.Song, editor);
        FileDetailsSections.AddLinks(sheet, path, reading.Cites, map);
        await editor.LoadAsync();
    }
}
